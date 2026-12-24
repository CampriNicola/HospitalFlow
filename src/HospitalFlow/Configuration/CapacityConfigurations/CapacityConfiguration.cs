using System;

namespace HospitalFlow.Configuration;

/// <summary>
/// Parametri immutabili relativi alla dimensione dei buffer e dei pool/semafori concorrenti
/// della pipeline (sala d'attesa, infermieri, medici e produttori).
/// </summary>
public sealed record CapacityConfiguration
{
    private readonly int _waitingRoomCapacity;
    private readonly int _nurseCount;
    private readonly int _doctorCount;
    private readonly int _producerCount;

    public CapacityConfiguration(
        int waitingRoomCapacity,
        int nurseCount,
        int doctorCount,
        int producerCount)
    {
        _waitingRoomCapacity = EnsurePositive(waitingRoomCapacity, nameof(waitingRoomCapacity), "capienza sala d'attesa");
        _nurseCount = EnsurePositive(nurseCount, nameof(nurseCount), "numero di infermieri");
        _doctorCount = EnsurePositive(doctorCount, nameof(doctorCount), "numero di medici");
        _producerCount = EnsurePositive(producerCount, nameof(producerCount), "numero di produttori");
    }

    public int WaitingRoomCapacity
    {
        get => _waitingRoomCapacity;
        init => _waitingRoomCapacity = EnsurePositive(value, nameof(WaitingRoomCapacity), "capienza sala d'attesa");
    }

    public int NurseCount
    {
        get => _nurseCount;
        init => _nurseCount = EnsurePositive(value, nameof(NurseCount), "numero di infermieri");
    }

    public int DoctorCount
    {
        get => _doctorCount;
        init => _doctorCount = EnsurePositive(value, nameof(DoctorCount), "numero di medici");
    }

    public int ProducerCount
    {
        get => _producerCount;
        init => _producerCount = EnsurePositive(value, nameof(ProducerCount), "numero di produttori");
    }

    public static CapacityConfiguration Default { get; } = new(
        waitingRoomCapacity: 20,
        nurseCount: 3,
        doctorCount: 4,
        producerCount: 2);

    public void Validate()
    {
        EnsurePositive(_waitingRoomCapacity, nameof(WaitingRoomCapacity), "capienza sala d'attesa");
        EnsurePositive(_nurseCount, nameof(NurseCount), "numero di infermieri");
        EnsurePositive(_doctorCount, nameof(DoctorCount), "numero di medici");
        EnsurePositive(_producerCount, nameof(ProducerCount), "numero di produttori");
    }

    private static int EnsurePositive(int value, string paramName, string description)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(
                paramName,
                value,
                $"Il parametro '{description}' deve essere strettamente positivo.");
        }

        return value;
    }
}

