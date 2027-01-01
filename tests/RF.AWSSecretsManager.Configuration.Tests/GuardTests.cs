using Amazon.SecretsManager;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace RF.AWSSecretsManager.Configuration.Tests;

/// <summary>Missing arguments are rejected by name, and a delay of zero or less does not wait.</summary>
public class GuardTests
{
    [Theory]
    [InlineData("secretName")]
    [InlineData("client")]
    [InlineData("options")]
    [InlineData("delayStrategy")]
    public void Source_rejects_a_missing_argument(string missing)
    {
        // Act
        var act = () => new AWSSecretsManagerConfigurationSource(
            missing == "secretName" ? null! : "my/secret",
            missing == "client" ? null! : Substitute.For<IAmazonSecretsManager>(),
            missing == "options" ? null! : new AWSSecretsManagerOptions(),
            logger: null,
            missing == "delayStrategy" ? null! : new RecordingDelayStrategy(),
            disposeClient: false);

        // Assert
        act.Should().Throw<ArgumentNullException>().WithParameterName(missing);
    }

    [Fact]
    public void Adding_to_a_missing_builder_by_secret_name_is_rejected()
    {
        // Arrange
        IConfigurationBuilder builder = null!;

        // Act
        var act = () => builder.AddAWSSecretsManager("my/secret");

        // Assert
        act.Should().Throw<ArgumentNullException>().WithParameterName("builder");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)] // Thread.Sleep(-1) would wait forever.
    public void Delay_of_zero_or_less_returns_at_once(int milliseconds)
    {
        // Act
        var act = () => new ThreadSleepDelayStrategy().Delay(milliseconds);

        // Assert
        act.Should().NotThrow();
    }
}
