namespace SportsCenterManagement.Infrastructure.Payments;

/// <summary>Wakes active payment requests after the settlement transaction commits.</summary>
public sealed class PaymentStatusNotifier
{
    private readonly object gate = new();
    private readonly Dictionary<Guid, HashSet<Subscription>> subscriptions = [];

    public Subscription Subscribe(Guid paymentId)
    {
        lock (gate)
        {
            var subscription = new Subscription(this, paymentId);
            if (!subscriptions.TryGetValue(paymentId, out var listeners))
                subscriptions[paymentId] = listeners = [];
            listeners.Add(subscription);
            return subscription;
        }
    }

    public void Publish(Guid paymentId)
    {
        lock (gate)
        {
            if (subscriptions.TryGetValue(paymentId, out var listeners))
                foreach (var listener in listeners) listener.Completion.TrySetResult();
        }
    }

    public sealed class Subscription(PaymentStatusNotifier owner, Guid paymentId) : IDisposable
    {
        internal TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task Changed => Completion.Task;

        public void Dispose()
        {
            lock (owner.gate)
            {
                if (!owner.subscriptions.TryGetValue(paymentId, out var listeners)) return;
                listeners.Remove(this);
                if (listeners.Count == 0) owner.subscriptions.Remove(paymentId);
            }
        }
    }
}
