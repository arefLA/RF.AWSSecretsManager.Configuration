using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace RF.AWSSecretsManager.Configuration.Tests;

/// <summary>JSON secrets that hold an unpaired UTF-16 surrogate (GitHub issue #16).</summary>
public class UndecodableJsonSecretTests
{
    private const string SecretName = "prod/myapp/settings";

    private const string EscapeProblem =
        "a name or value has an unpaired UTF-16 surrogate (a broken \\u escape). Correct the secret value.";

    private const string RawCharacterProblem =
        "the text has an unpaired UTF-16 surrogate character. Correct the secret value.";

    private static AWSSecretsManagerConfigurationProvider CreateProvider(
        string secretString,
        TestLogger logger,
        bool maskSecretName = false)
    {
        var client = Substitute.For<IAmazonSecretsManager>();
        client
            .GetSecretValueAsync(Arg.Any<GetSecretValueRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new GetSecretValueResponse { SecretString = secretString }));

        var source = new AWSSecretsManagerConfigurationSource(
            SecretName,
            client,
            new AWSSecretsManagerOptions { MaskSecretNameInLogs = maskSecretName },
            logger,
            new RecordingDelayStrategy(),
            disposeClient: false);

        return new AWSSecretsManagerConfigurationProvider(source);
    }

    public static TheoryData<string, string> UndecodableSecrets => new()
    {
        { """{"a":"\ud800"}""", EscapeProblem },
        { """{"a":"\udc00"}""", EscapeProblem },
        { """{"a":"\ud800\u005A"}""", EscapeProblem },
        { """{"\udc00":"x"}""", EscapeProblem },
        { """{"outer":{"a":"\ud800"}}""", EscapeProblem },
        { "{\"a\":\"" + '\ud800' + "\"}", RawCharacterProblem },
        { "{\"a\":[\"" + '\ud800' + "\"],\"b\":\"1\"}", RawCharacterProblem }
    };

    // Not serialized: a raw unpaired surrogate does not survive the test runner's serialization.
    [Theory]
    [MemberData(nameof(UndecodableSecrets), DisableDiscoveryEnumeration = true)]
    public void Undecodable_text_fails_with_a_logged_error_that_shows_no_secret_text(
        string secretString,
        string problem)
    {
        // Arrange
        var logger = new TestLogger();
        var provider = CreateProvider(secretString, logger);

        // Act
        var act = () => provider.Load();

        // Assert - the exact texts, so nothing from the secret or the .NET message can be in them
        var exception = act.Should().Throw<InvalidOperationException>().Which;
        var expected = $"AWS Secrets Manager secret '{SecretName}' does not contain valid JSON: {problem}";
        exception.Message.Should().Be(expected);
        exception.InnerException.Should().BeNull();
        logger.Entries.Should().Equal((LogLevel.Error, expected));
    }

    [Fact]
    public void Undecodable_text_error_hides_the_secret_name_when_masking_is_on()
    {
        // Arrange
        var logger = new TestLogger();
        var provider = CreateProvider("""{"a":"\ud800"}""", logger, maskSecretName: true);

        // Act
        var act = () => provider.Load();

        // Assert
        act.Should().Throw<InvalidOperationException>().Which.Message.Should().NotContain(SecretName);
        logger.Messages.Should().ContainSingle().Which.Should().NotContain(SecretName);
    }

    [Fact]
    public void Valid_surrogate_pair_still_loads()
    {
        // Arrange
        var provider = CreateProvider("""{"a":"\ud83d\ude00"}""", new TestLogger());

        // Act
        provider.Load();

        // Assert
        provider.TryGet("a", out var value).Should().BeTrue();
        value.Should().Be("\ud83d\ude00");
    }

    [Fact]
    public void Broken_escape_inside_an_ignored_array_still_loads()
    {
        // Arrange
        var provider = CreateProvider("""{"a":["\ud800"],"b":"1"}""", new TestLogger());

        // Act
        provider.Load();

        // Assert
        provider.TryGet("b", out var value).Should().BeTrue();
        value.Should().Be("1");
    }
}
