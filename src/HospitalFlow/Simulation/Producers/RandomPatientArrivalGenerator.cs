using System;
using HospitalFlow.Configuration;
using HospitalFlow.Domain.Patients.Entities;
using HospitalFlow.Domain.Patients.ValueObjects;
using HospitalFlow.Domain.TriageAndPriority.ValueObjects;
using HospitalFlow.Simulation.Contracts;

namespace HospitalFlow.Simulation.Producers;

/// <summary>
/// Generatore di pazienti guidato da un'istanza <see cref="Random"/> dedicata (thread-safe
/// per costruzione, un'istanza per produttore) e deterministica rispetto al seed fornito.
/// </summary>
public sealed class RandomPatientArrivalGenerator : IPatientArrivalGenerator
{
    private static readonly TriageCode[] OrderedCodes = Enum.GetValues<TriageCode>();

    private readonly PatientIdGenerator _idGenerator;
    private readonly TimeConfiguration _timeConfiguration;
    private readonly TriageCodeDistribution _triageDistribution;
    private readonly Random _random;

    public RandomPatientArrivalGenerator(
        PatientIdGenerator idGenerator,
        TimeConfiguration timeConfiguration,
        TriageCodeDistribution triageDistribution,
        int seed)
    {
        ArgumentNullException.ThrowIfNull(idGenerator);
        ArgumentNullException.ThrowIfNull(timeConfiguration);
        ArgumentNullException.ThrowIfNull(triageDistribution);

        timeConfiguration.Validate();
        triageDistribution.Validate();

        _idGenerator = idGenerator;
        _timeConfiguration = timeConfiguration;
        _triageDistribution = triageDistribution;
        _random = new Random(seed);
    }

    public TimeSpan NextArrivalDelay() =>
        SampleDuration(_timeConfiguration.ArrivalInterval);

    public Patient CreatePatient(DateTimeOffset arrivedAt)
    {
        var id = _idGenerator.NextId();
        var initialCode = SampleTriageCode();
        var estimatedDurations = new CareDurations(
            triageDuration: SampleDuration(_timeConfiguration.TriageDuration),
            treatmentDuration: SampleDuration(_timeConfiguration.TreatmentDuration));

        return new Patient(id, arrivedAt, initialCode, estimatedDurations);
    }

    private TimeSpan SampleDuration(DurationRange range)
    {
        if (range.Min == range.Max)
        {
            return range.Min;
        }

        var deltaTicks = range.Max.Ticks - range.Min.Ticks;
        var offsetTicks = (long)Math.Round(_random.NextDouble() * deltaTicks);
        return TimeSpan.FromTicks(range.Min.Ticks + offsetTicks);
    }

    private TriageCode SampleTriageCode()
    {
        var roll = _random.NextDouble();
        var cumulative = 0.0;

        foreach (var code in OrderedCodes)
        {
            cumulative += _triageDistribution.GetProbability(code);
            if (roll <= cumulative)
            {
                return code;
            }
        }

        return OrderedCodes[^1];
    }
}

