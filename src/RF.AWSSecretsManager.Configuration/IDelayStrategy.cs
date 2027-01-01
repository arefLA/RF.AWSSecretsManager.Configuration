namespace RF.AWSSecretsManager.Configuration;

/// <summary>
/// Abstraction over time delays to make retry logic testable.
/// </summary>
/// <example>
/// <code>
/// public sealed class NoDelayStrategy : IDelayStrategy
/// {
///     public void Delay(int milliseconds) { }
/// }
/// </code>
/// </example>
public interface IDelayStrategy
{
    /// <summary>
    /// Performs a delay for the specified duration.
    /// </summary>
    /// <param name="milliseconds">The delay duration in milliseconds.</param>
    /// <example>
    /// <code>
    /// delayStrategy.Delay(1000);
    /// </code>
    /// </example>
    void Delay(int milliseconds);
}

/// <summary>
/// Default <see cref="IDelayStrategy"/> implementation that uses <see cref="System.Threading.Thread.Sleep(int)"/>.
/// </summary>
/// <example>
/// <code>
/// IDelayStrategy delayStrategy = new ThreadSleepDelayStrategy();
/// </code>
/// </example>
public sealed class ThreadSleepDelayStrategy : IDelayStrategy
{
    /// <inheritdoc />
    /// <example>
    /// <code>
    /// new ThreadSleepDelayStrategy().Delay(1000);
    /// </code>
    /// </example>
    public void Delay(int milliseconds)
    {
        if (milliseconds <= 0)
        {
            return;
        }

        Thread.Sleep(milliseconds);
    }
}

