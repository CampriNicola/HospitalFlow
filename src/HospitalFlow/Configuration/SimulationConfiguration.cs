using System;
using HospitalFlow.Domain.Admissions.Policies;
using HospitalFlow.Domain.Treatments.Policies;
using HospitalFlow.Domain.TriageAndPriority.Policies;

namespace HospitalFlow.Configuration;

/// <summary>
/// Radice immutabile e validata della configurazione di una simulazione HospitalFlow.
/// </summary>
public sealed record SimulationConfiguration
{
    private readonly TimeConfiguration _timings;
    private readonly CapacityConfiguration _capacities;
    private readonly AgingConfiguration _aging;
    private readonly TriageCodeDistribution _triageDistribution;
    private readonly PipelineOptions _pipeline;

    public SimulationConfiguration(
        TimeConfiguration timings,
        CapacityConfiguration capacities,
        AgingConfiguration aging,
        TriageCodeDistribution triageDistribution,
        PipelineOptions pipeline,
        int? randomSeed = null)
    {
        ArgumentNullException.ThrowIfNull(timings);
        ArgumentNullException.ThrowIfNull(capacities);
        ArgumentNullException.ThrowIfNull(aging);
        ArgumentNullException.ThrowIfNull(triageDistribution);
        ArgumentNullException.ThrowIfNull(pipeline);

        _timings = timings;
        _capacities = capacities;
        _aging = aging;
        _triageDistribution = triageDistribution;
        _pipeline = pipeline;
        RandomSeed = randomSeed;

        Validate();
    }

    public TimeConfiguration Timings
    {
        get => _timings;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            value.Validate();
            _timings = value;
        }
    }

    public CapacityConfiguration Capacities
    {
        get => _capacities;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            value.Validate();
            _capacities = value;
        }
    }

    public AgingConfiguration Aging
    {
        get => _aging;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            value.Validate();
            _aging = value;
        }
    }

    public TriageCodeDistribution TriageDistribution
    {
        get => _triageDistribution;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            value.Validate();
            _triageDistribution = value;
        }
    }

    public PipelineOptions Pipeline
    {
        get => _pipeline;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            value.Validate();
            _pipeline = value;
        }
    }

    /// <summary>
    /// Seed opzionale per garantire riproducibilità deterministica degli scenari.
    /// </summary>
    public int? RandomSeed { get; init; }

    public static SimulationConfiguration Default { get; } = new(
        timings: TimeConfiguration.Default,
        capacities: CapacityConfiguration.Default,
        aging: AgingConfiguration.Default,
        triageDistribution: TriageCodeDistribution.Default,
        pipeline: PipelineOptions.Default,
        randomSeed: 42);

    /// <summary>
    /// Esegue la validazione completa di tutte le sezioni e delle invarianti trasversali.
    /// </summary>
    public void Validate()
    {
        _timings.Validate();
        _capacities.Validate();
        _aging.Validate();
        _triageDistribution.Validate();
        _pipeline.Validate();
    }

    public IAdmissionPolicy CreateAdmissionPolicy() => _pipeline.CreateAdmissionPolicy();

    public ITreatmentStaffingPolicy CreateStaffingPolicy() => _pipeline.CreateStaffingPolicy();

    public IAgingPolicy? CreateAgingPolicy() => _aging.CreatePolicy();
}

