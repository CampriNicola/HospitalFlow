using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HospitalFlow.Configuration;
using HospitalFlow.Domain.Patients.Entities;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.Staffing.Entities;
using HospitalFlow.Domain.Staffing.ValueObjects;
using HospitalFlow.Domain.Treatments.Services;
using HospitalFlow.Scheduling;
using HospitalFlow.Simulation.Buffers;
using HospitalFlow.Simulation.Clock;
using HospitalFlow.Simulation.Contracts;
using HospitalFlow.Simulation.Events;
using HospitalFlow.Simulation.Models;
using HospitalFlow.Simulation.Producers;
using HospitalFlow.Simulation.Staffing;
using HospitalFlow.Simulation.Workers;

namespace HospitalFlow.Simulation.Orchestration;

/// <summary>
/// Orchestratore della pipeline asincrona di HospitalFlow.
/// Gestisce la composizione operativa degli stadi, la propagazione del <see cref="CancellationToken"/>,
/// la gestione delle eccezioni nei task in background e il protocollo di chiusura topologica ordinata:
/// 1. stop produttori -&gt; 2. chiusura sala d'attesa -&gt; 3. drain infermieri -&gt;
/// 4. chiusura scheduler -&gt; 5. drain medici -&gt; 6. arresto loop aging.
/// </summary>
public sealed class HospitalSimulationOrchestrator : ISimulationOrchestrator
{
    private readonly SimulationConfiguration _configuration;
    private readonly IDomainEventSink _eventSink;
    private readonly TimeProvider _realTimeProvider;
    private readonly DateTimeOffset? _startSimulatedTime;

    public HospitalSimulationOrchestrator(
        SimulationConfiguration configuration,
        IDomainEventSink? eventSink = null,
        TimeProvider? realTimeProvider = null,
        DateTimeOffset? startSimulatedTime = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        configuration.Validate();

        _configuration = configuration;
        _eventSink = eventSink ?? NoOpDomainEventSink.Instance;
        _realTimeProvider = realTimeProvider ?? TimeProvider.System;
        _startSimulatedTime = startSimulatedTime;
    }

    public async Task<SimulationRunResult> RunAsync(CancellationToken cancellationToken = default)
    {
        var realStartTimestamp = _realTimeProvider.GetTimestamp();
        var clock = new ScaledSimulationTimeProvider(
            _configuration.Timings.TimeScale,
            _startSimulatedTime,
            _realTimeProvider);
        var startedAt = clock.StartSimulatedTime;

        var waitingRoom = new BoundedWaitingRoom(
            _configuration.Capacities.WaitingRoomCapacity,
            _configuration.CreateAdmissionPolicy(),
            clock,
            _eventSink);

        var (nursePool, doctorPool) = CreateStaffPools(startedAt);
        var staffPools = new HospitalStaffPools(nursePool, doctorPool);

        var promotionAdapter = new PromotionEventSinkAdapter(_eventSink);
        var scheduler = new PriorityPatientScheduler(
            _configuration.Aging,
            _configuration.Timings,
            priorityOrderStrategy: null,
            timeProvider: clock,
            promotionSink: promotionAdapter);

        var collaborativeService = new CollaborativeTreatmentService(
            _configuration.CreateStaffingPolicy());

        var generatedPatients = new ConcurrentQueue<Patient>();
        var idGenerator = new PatientIdGenerator();
        var producerSeeds = CreateProducerSeeds(
            _configuration.Capacities.ProducerCount,
            _configuration.RandomSeed);

        using var arrivalCutoffCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var workerCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var agingCts = CancellationTokenSource.CreateLinkedTokenSource(workerCts.Token);

        var realSimulationDuration = _configuration.Timings.ToRealDuration(
            _configuration.Timings.SimulationDuration);
        arrivalCutoffCts.CancelAfter(realSimulationDuration);

        // Avvio stadi downstream -> upstream per essere subito pronti a ricevere i primi arrivi.
        var agingTask = scheduler.RunAgingLoopAsync(agingCts.Token);

        var doctorTasks = StartDoctorWorkers(
            scheduler,
            staffPools,
            collaborativeService,
            clock,
            workerCts.Token);

        var nurseTasks = StartNurseWorkers(
            waitingRoom,
            nursePool,
            scheduler,
            clock,
            workerCts.Token);

        var producerTasks = StartProducers(
            producerSeeds,
            idGenerator,
            waitingRoom,
            clock,
            generatedPatients.Enqueue,
            arrivalCutoffCts.Token,
            workerCts.Token);

        Exception? fatalException = null;

        try
        {
            // 1. Attendere l'arresto dei produttori (scadenza giornata o cancellazione esterna).
            await AwaitStageIgnoringCancellationAsync(producerTasks).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            fatalException ??= ex;
            workerCts.Cancel();
        }
        finally
        {
            // 2. Chiudere sempre la sala d'attesa ai nuovi ingressi.
            waitingRoom.Complete();
        }

        if (!_configuration.Pipeline.DrainAdmittedOnShutdown && !workerCts.IsCancellationRequested)
        {
            workerCts.Cancel();
        }

        try
        {
            // 3. Attendere lo smaltimento (drain) dei pazienti in sala d'attesa da parte degli infermieri.
            await AwaitStageIgnoringCancellationAsync(nurseTasks).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            fatalException ??= ex;
            workerCts.Cancel();
        }
        finally
        {
            // 4. Chiudere sempre lo scheduler medico al termine del lavoro degli infermieri.
            scheduler.Complete();
        }

        try
        {
            // 5. Attendere lo smaltimento (drain) della coda medica da parte dei medici.
            await AwaitStageIgnoringCancellationAsync(doctorTasks).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            fatalException ??= ex;
            workerCts.Cancel();
        }
        finally
        {
            // 6. Arrestare ordinatamente il loop periodico di aging.
            agingCts.Cancel();
        }

        try
        {
            await AwaitStageIgnoringCancellationAsync([agingTask]).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            fatalException ??= ex;
        }

        if (fatalException is not null)
        {
            throw fatalException;
        }

        var completedAt = clock.GetUtcNow();
        var realElapsed = _realTimeProvider.GetElapsedTime(realStartTimestamp);

        return BuildRunResult(
            startedAt,
            completedAt,
            realElapsed,
            cancellationToken.IsCancellationRequested,
            generatedPatients,
            waitingRoom.GetSnapshot(),
            scheduler.GetSnapshot());
    }

    private (ResourcePool<Nurse> Nurses, ResourcePool<Doctor> Doctors) CreateStaffPools(
        DateTimeOffset availableSince)
    {
        var nurses = new List<Nurse>(_configuration.Capacities.NurseCount);
        var nextResourceId = 1;

        for (var i = 1; i <= _configuration.Capacities.NurseCount; i++)
        {
            nurses.Add(new Nurse(new ResourceId(nextResourceId++), $"Infermiere-{i}", availableSince));
        }

        var doctors = new List<Doctor>(_configuration.Capacities.DoctorCount);
        for (var i = 1; i <= _configuration.Capacities.DoctorCount; i++)
        {
            doctors.Add(new Doctor(new ResourceId(nextResourceId++), $"Medico-{i}", availableSince));
        }

        return (new ResourcePool<Nurse>(nurses), new ResourcePool<Doctor>(doctors));
    }

    private static int[] CreateProducerSeeds(int producerCount, int? rootSeed)
    {
        var seedGenerator = rootSeed.HasValue ? new Random(rootSeed.Value) : new Random();
        var seeds = new int[producerCount];

        for (var i = 0; i < producerCount; i++)
        {
            seeds[i] = seedGenerator.Next();
        }

        return seeds;
    }

    private Task[] StartProducers(
        int[] producerSeeds,
        PatientIdGenerator idGenerator,
        IWaitingRoomBuffer waitingRoom,
        TimeProvider clock,
        Action<Patient> onPatientGenerated,
        CancellationToken stopGeneratingToken,
        CancellationToken hardCancellationToken)
    {
        var tasks = new Task[producerSeeds.Length];

        for (var i = 0; i < producerSeeds.Length; i++)
        {
            var generator = new RandomPatientArrivalGenerator(
                idGenerator,
                _configuration.Timings,
                _configuration.TriageDistribution,
                producerSeeds[i]);

            var runner = new ArrivalProducerRunner(
                generator,
                waitingRoom,
                _configuration.Timings,
                clock,
                _eventSink,
                onPatientGenerated);

            tasks[i] = runner.RunAsync(stopGeneratingToken, hardCancellationToken);
        }

        return tasks;
    }

    private Task[] StartNurseWorkers(
        IWaitingRoomBuffer waitingRoom,
        IStaffPool<Nurse> nursePool,
        PriorityPatientScheduler scheduler,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var tasks = new Task[_configuration.Capacities.NurseCount];

        for (var i = 0; i < tasks.Length; i++)
        {
            var worker = new NurseTriageWorker(
                waitingRoom,
                nursePool,
                scheduler,
                _configuration.Timings,
                clock,
                _eventSink);

            tasks[i] = worker.RunAsync(cancellationToken);
        }

        return tasks;
    }

    private Task[] StartDoctorWorkers(
        PriorityPatientScheduler scheduler,
        HospitalStaffPools staffPools,
        CollaborativeTreatmentService collaborativeService,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var tasks = new Task[_configuration.Capacities.DoctorCount];

        for (var i = 0; i < tasks.Length; i++)
        {
            var worker = new DoctorTreatmentWorker(
                scheduler,
                staffPools,
                collaborativeService,
                _configuration.Timings,
                clock,
                _eventSink);

            tasks[i] = worker.RunAsync(cancellationToken);
        }

        return tasks;
    }

    private static async Task AwaitStageIgnoringCancellationAsync(Task[] tasks)
    {
        try
        {
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Se un task è fallito con un'eccezione non di cancellazione, rilanciamola:
            // non vogliamo mai nascondere errori reali insieme a una cancellazione cooperativa.
            List<Exception>? unexpected = null;
            foreach (var task in tasks)
            {
                if (task.IsFaulted && task.Exception is not null)
                {
                    unexpected ??= [];
                    unexpected.AddRange(task.Exception.Flatten().InnerExceptions);
                }
            }

            if (unexpected is { Count: 1 })
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(unexpected[0]).Throw();
            }

            if (unexpected is { Count: > 1 })
            {
                throw new AggregateException(unexpected);
            }
        }
    }

    private static SimulationRunResult BuildRunResult(
        DateTimeOffset startedAt,
        DateTimeOffset completedAt,
        TimeSpan realElapsed,
        bool wasCancelled,
        IEnumerable<Patient> generatedPatients,
        WaitingRoomSnapshot waitingRoomSnapshot,
        Scheduling.Models.SchedulingSnapshot schedulingSnapshot)
    {
        var generated = 0;
        var admitted = 0;
        var diverted = 0;
        var discharged = 0;
        var remaining = 0;
        var inWaitingRoom = 0;
        var inTriage = 0;
        var inMedicalQueue = 0;
        var inTreatment = 0;

        foreach (var patient in generatedPatients)
        {
            generated++;

            if (patient.AdmittedAt is not null)
            {
                admitted++;
            }

            switch (patient.Status)
            {
                case PatientStatus.Discharged:
                    discharged++;
                    break;
                case PatientStatus.Diverted:
                    diverted++;
                    break;
                case PatientStatus.InWaitingRoom:
                    remaining++;
                    inWaitingRoom++;
                    break;
                case PatientStatus.InTriage:
                    remaining++;
                    inTriage++;
                    break;
                case PatientStatus.InMedicalQueue:
                    remaining++;
                    inMedicalQueue++;
                    break;
                case PatientStatus.InTreatment:
                    remaining++;
                    inTreatment++;
                    break;
                case PatientStatus.Arrived:
                    remaining++;
                    break;
            }
        }

        return new SimulationRunResult(
            StartedAt: startedAt,
            CompletedAt: completedAt,
            RealElapsed: realElapsed,
            WasCancelled: wasCancelled,
            GeneratedCount: generated,
            AdmittedCount: admitted,
            DivertedCount: diverted,
            DischargedCount: discharged,
            RemainingCount: remaining,
            InWaitingRoomRemaining: inWaitingRoom,
            InTriageRemaining: inTriage,
            InMedicalQueueRemaining: inMedicalQueue,
            InTreatmentRemaining: inTreatment,
            WaitingRoomSnapshot: waitingRoomSnapshot,
            SchedulingSnapshot: schedulingSnapshot);
    }
}

