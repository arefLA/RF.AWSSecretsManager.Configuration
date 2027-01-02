using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace RF.AWSSecretsManager.Configuration.Tests;

/// <summary>How <see cref="AWSSecretsManagerOptions.KeyPrefix"/> scopes the loaded keys.</summary>
public class KeyPrefixTests
{
    private const string Json = """{"User":"u","Database":{"Password":"p"}}""";

    private static IAmazonSecretsManager ClientReturning(string secret)
    {
        var client = Substitute.For<IAmazonSecretsManager>();
        client
            .GetSecretValueAsync(Arg.Any<GetSecretValueRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new GetSecretValueResponse { Name = "app/token", SecretString = secret }));

        return client;
    }

    private static IConfigurationRoot Build(string secret, string? keyPrefix, string? plaintextKey = null) =>
        new ConfigurationBuilder()
            .AddAWSSecretsManager(options =>
            {
                options.SecretName = "app/token";
                options.Client = ClientReturning(secret);
                options.KeyPrefix = keyPrefix;
                options.PlaintextKey = plaintextKey;
            })
            .Build();

    private static IEnumerable<string> Values(IConfiguration configuration) =>
        configuration.AsEnumerable().Where(pair => pair.Value is not null).Select(pair => pair.Key);

    [Theory]
    [InlineData("Secrets", "Secrets")]
    [InlineData("Secrets:", "Secrets")]
    [InlineData("App:Secrets", "App:Secrets")]
    [InlineData("  App : Secrets :  ", "App:Secrets")]
    public void Json_keys_are_placed_under_the_prefix(string keyPrefix, string section)
    {
        // Act
        var configuration = Build(Json, keyPrefix);

        // Assert
        Values(configuration).Should().BeEquivalentTo($"{section}:User", $"{section}:Database:Password");
        configuration[$"{section}:Database:Password"].Should().Be("p");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_prefix_leaves_keys_unchanged(string? keyPrefix)
    {
        // Act
        var configuration = Build(Json, keyPrefix);

        // Assert
        Values(configuration).Should().BeEquivalentTo("User", "Database:Password");
    }

    [Theory]
    [InlineData(null, "Secrets:token")]
    [InlineData("Api:Key", "Secrets:Api:Key")]
    public void Plaintext_key_is_placed_under_the_prefix(string? plaintextKey, string expectedKey)
    {
        // Act
        var configuration = Build("abc", "Secrets", plaintextKey);

        // Assert
        Values(configuration).Should().Equal(expectedKey);
        configuration[expectedKey].Should().Be("abc");
    }

    [Fact]
    public void Prefixed_keys_stay_case_insensitive()
    {
        // Act
        var configuration = Build(Json, "Secrets");

        // Assert
        configuration["SECRETS:user"].Should().Be("u");
    }

    [Theory]
    [InlineData(":")]
    [InlineData(":A")]
    [InlineData("A::")]
    [InlineData("A::B")]
    [InlineData("A: :B")]
    public void Prefix_with_an_empty_segment_fails_before_aws_is_called(string keyPrefix)
    {
        // Arrange
        var client = ClientReturning(Json);
        var logger = new TestLogger();
        var builder = new ConfigurationBuilder().AddAWSSecretsManager(options =>
        {
            options.SecretName = "app/token";
            options.Client = client;
            options.Logger = logger;
            options.KeyPrefix = keyPrefix;
        });

        // Act
        var act = () => builder.Build();

        // Assert
        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"AWSSecretsManagerOptions.KeyPrefix '{keyPrefix}' is not a valid configuration key*Remove the extra ':' from AWSSecretsManagerOptions.KeyPrefix in your code (used for secret 'app/token').");
        logger.Messages.Should().ContainSingle().Which.Should().Contain(
            "Remove the extra ':' from AWSSecretsManagerOptions.KeyPrefix in your code (used for secret 'app/token').");
        client.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public void Different_prefixes_keep_the_same_key_of_two_secrets_apart()
    {
        // Act
        var configuration = new ConfigurationBuilder()
            .AddAWSSecretsManager(options =>
            {
                options.SecretName = "first";
                options.Client = ClientReturning("""{"Key":"1"}""");
                options.KeyPrefix = "First";
            })
            .AddAWSSecretsManager(options =>
            {
                options.SecretName = "second";
                options.Client = ClientReturning("""{"Key":"2"}""");
                options.KeyPrefix = "Second";
            })
            .Build();

        // Assert
        configuration["First:Key"].Should().Be("1");
        configuration["Second:Key"].Should().Be("2");
    }

    [Fact]
    public void Same_key_in_two_secrets_without_a_prefix_takes_the_value_added_later()
    {
        // Act
        var configuration = new ConfigurationBuilder()
            .AddAWSSecretsManager("first", ClientReturning("""{"Key":"1","OnlyFirst":"a"}"""))
            .AddAWSSecretsManager("second", ClientReturning("""{"Key":"2"}"""))
            .Build();

        // Assert
        configuration["Key"].Should().Be("2");
        configuration["OnlyFirst"].Should().Be("a");
    }

    [Fact]
    public void Reloading_does_not_add_the_prefix_twice()
    {
        // Arrange
        var configuration = Build(Json, "Secrets");

        // Act
        configuration.Reload();

        // Assert
        Values(configuration).Should().BeEquivalentTo("Secrets:User", "Secrets:Database:Password");
    }

    [Fact]
    public void Json_null_value_is_kept_under_the_prefix()
    {
        // Act
        var configuration = Build("""{"a":null}""", "Secrets");

        // Assert
        configuration.Providers.Single().TryGet("Secrets:a", out var value).Should().BeTrue();
        value.Should().BeNull();
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""["a"]""")]
    public void Json_without_keys_adds_nothing_not_even_the_prefix(string secret)
    {
        // Act
        var configuration = Build(secret, "Secrets");

        // Assert
        configuration.AsEnumerable().Should().BeEmpty();
    }
}
