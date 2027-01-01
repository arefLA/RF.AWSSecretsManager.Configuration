using System.Net;
using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;
using FluentAssertions;
using NSubstitute;

namespace RF.AWSSecretsManager.Configuration.Tests;

/// <summary>Which AWS errors are retried and which are rethrown at once.</summary>
public class RetryClassificationTests
{
    private static (AWSSecretsManagerConfigurationProvider Provider, IAmazonSecretsManager Client, RecordingDelayStrategy Delay)
        CreateProvider(Exception failure)
    {
        var client = Substitute.For<IAmazonSecretsManager>();
        client
            .GetSecretValueAsync(Arg.Any<GetSecretValueRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                _ => Task.FromException<GetSecretValueResponse>(failure),
                _ => Task.FromResult(new GetSecretValueResponse { SecretString = """{"a":"1"}""" }));

        var delay = new RecordingDelayStrategy();
        var source = new AWSSecretsManagerConfigurationSource(
            "my/secret",
            client,
            new AWSSecretsManagerOptions(),
            logger: null,
            delay,
            disposeClient: false);

        return (new AWSSecretsManagerConfigurationProvider(source), client, delay);
    }

    [Theory]
    [InlineData(HttpStatusCode.RequestTimeout, null)]
    [InlineData(HttpStatusCode.TooManyRequests, null)]
    [InlineData(HttpStatusCode.InternalServerError, null)]
    [InlineData(HttpStatusCode.ServiceUnavailable, null)]
    [InlineData(HttpStatusCode.BadRequest, "ThrottlingException")]
    [InlineData(HttpStatusCode.BadRequest, "Throttling")]
    public void Transient_error_is_retried_once_and_the_secret_then_loads(HttpStatusCode status, string? errorCode)
    {
        // Arrange
        var failure = new AmazonSecretsManagerException("boom") { StatusCode = status, ErrorCode = errorCode };
        var (provider, client, delay) = CreateProvider(failure);

        // Act
        provider.Load();

        // Assert
        provider.TryGet("a", out var value).Should().BeTrue();
        value.Should().Be("1");
        client.ReceivedCalls().Should().HaveCount(2);
        delay.Delays.Should().Equal(1000);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "ValidationException")]
    [InlineData(HttpStatusCode.Forbidden, "AccessDeniedException")]
    public void Other_error_is_rethrown_without_a_retry(HttpStatusCode status, string errorCode)
    {
        // Arrange
        var failure = new AmazonSecretsManagerException("boom") { StatusCode = status, ErrorCode = errorCode };
        var (provider, client, delay) = CreateProvider(failure);

        // Act
        var act = () => provider.Load();

        // Assert
        act.Should().Throw<InvalidOperationException>().Which.InnerException.Should().BeSameAs(failure);
        client.ReceivedCalls().Should().HaveCount(1);
        delay.Delays.Should().BeEmpty();
    }

    public static TheoryData<Exception> NoResponseFailures => new()
    {
        new HttpRequestException("connection dropped"),
        new TaskCanceledException("client timeout")
    };

    [Theory]
    [MemberData(nameof(NoResponseFailures))]
    public void Request_without_a_response_is_not_retried(Exception failure)
    {
        // Arrange
        var (provider, client, delay) = CreateProvider(failure);

        // Act
        var act = () => provider.Load();

        // Assert
        act.Should().Throw<InvalidOperationException>().Which.InnerException.Should().BeSameAs(failure);
        client.ReceivedCalls().Should().HaveCount(1);
        delay.Delays.Should().BeEmpty();
    }
}
