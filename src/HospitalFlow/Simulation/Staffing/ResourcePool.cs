using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using HospitalFlow.Domain.Staffing.Entities;
using HospitalFlow.Simulation.Contracts;

namespace HospitalFlow.Simulation.Staffing;

/// <summary>
/// Pool thread-safe, asincrono e FIFO per risorse sanitarie a disponibilità limitata.
/// Impedisce doppia assegnazione, starvation dei richiedenti e thread pool starvation.
/// </summary>
public sealed class ResourcePool<TStaff> : IStaffPool<TStaff>
    where TStaff : HealthcareStaff
{
    private readonly Lock _sync = new();
    private readonly ReadOnlyCollection<TStaff> _members;
    private readonly HashSet<TStaff> _memberSet;
    private readonly HashSet<TStaff> _leased = [];
    private readonly Queue<TStaff> _available = new();
    private readonly LinkedList<TaskCompletionSource<TStaff>> _waiters = [];

    public ResourcePool(IEnumerable<TStaff> staffMembers)
    {
        ArgumentNullException.ThrowIfNull(staffMembers);

        var list = new List<TStaff>();
        _memberSet = [];

        foreach (var member in staffMembers)
        {
            ArgumentNullException.ThrowIfNull(member);

            if (!_memberSet.Add(member))
            {
                throw new ArgumentException(
                    $"La risorsa {member.Id} ({member.Name}) è duplicata nel pool.",
                    nameof(staffMembers));
            }

            list.Add(member);
            _available.Enqueue(member);
        }

        if (list.Count == 0)
        {
            throw new ArgumentException("Il pool sanitario deve contenere almeno una risorsa.", nameof(staffMembers));
        }

        _members = list.AsReadOnly();
    }

    public int TotalCount => _members.Count;

    public int AvailableCount
    {
        get
        {
            lock (_sync)
            {
                return _available.Count;
            }
        }
    }

    public ValueTask<StaffLease<TStaff>> AcquireAsync(CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<StaffLease<TStaff>>(cancellationToken);
        }

        TStaff? immediateStaff = null;
        TaskCompletionSource<TStaff>? waiter = null;

        lock (_sync)
        {
            if (_available.Count > 0 && _waiters.Count == 0)
            {
                immediateStaff = _available.Dequeue();
                _leased.Add(immediateStaff);
            }
            else
            {
                waiter = new TaskCompletionSource<TStaff>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                _waiters.AddLast(waiter);
            }
        }

        if (immediateStaff is not null)
        {
            return ValueTask.FromResult(new StaffLease<TStaff>(immediateStaff, Release));
        }

        return WaitForResourceAsync(waiter!, cancellationToken);
    }

    public IReadOnlyList<TStaff> GetMembers() => _members;

    private async ValueTask<StaffLease<TStaff>> WaitForResourceAsync(
        TaskCompletionSource<TStaff> waiter,
        CancellationToken cancellationToken)
    {
        await using var registration = cancellationToken.Register(
            static state =>
            {
                var (pool, pendingWaiter, token) =
                    ((ResourcePool<TStaff>, TaskCompletionSource<TStaff>, CancellationToken))state!;
                pool.CancelWaiter(pendingWaiter, token);
            },
            (this, waiter, cancellationToken));

        var staff = await waiter.Task.ConfigureAwait(false);
        return new StaffLease<TStaff>(staff, Release);
    }

    private void Release(TStaff staff)
    {
        TaskCompletionSource<TStaff>? waiterToSatisfy = null;

        lock (_sync)
        {
            if (!_memberSet.Contains(staff))
            {
                throw new InvalidOperationException(
                    $"Impossibile rilasciare la risorsa {staff.Id} ({staff.Name}): non appartiene a questo pool.");
            }

            if (!_leased.Remove(staff))
            {
                return;
            }

            while (_waiters.First is not null)
            {
                var node = _waiters.First;
                _waiters.RemoveFirst();

                if (!node.Value.Task.IsCompleted)
                {
                    waiterToSatisfy = node.Value;
                    _leased.Add(staff);
                    break;
                }
            }

            if (waiterToSatisfy is null)
            {
                _available.Enqueue(staff);
            }
        }

        if (waiterToSatisfy is not null && !waiterToSatisfy.TrySetResult(staff))
        {
            // Se il waiter è stato cancellato esattamente tra lo sblocco e TrySetResult,
            // restituiamo immediatamente la risorsa al pool per evitare resource leak.
            Release(staff);
        }
    }

    private void CancelWaiter(TaskCompletionSource<TStaff> waiter, CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            _waiters.Remove(waiter);
        }

        waiter.TrySetCanceled(cancellationToken);
    }
}

