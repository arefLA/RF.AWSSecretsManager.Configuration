using System.Net;
using Amazon.Runtime;
using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace RF.AWSSecretsManager.Configuration.Tests;

/// <summary>Every error says how to fix it, and keeps the AWS exception as the inner exception.</summary>
public class ErrorHintTests
{
    private const string SecretName = "prod/myapp/db-password";

    public static TheoryData<Exception, string> Failures => new()
    {
        { Aws("AccessDeniedException"), "Allow secretsmanager:GetSecretValue" },
        { Aws("ExpiredTokenException"), "Set or refresh the AWS credentials." },
        { Aws("UnrecognizedClientException"), "Set or refresh the AWS credentials." },
        { Aws("InvalidSignatureException"), "Set or refresh the AWS credentials." },
        { Aws("InvalidClientTokenId"), "Set or refresh the AWS credentials." },
        { Aws("ExpiredToken"), "Set or refresh the AWS credentials." },
        { new DecryptionFailureException("boom"), "Check that the KMS key" },
        { new InvalidRequestException("boom"), "not scheduled for deletion" },
        { new InvalidParameterException("boom"), "Check the secret name" },
        { Aws("SomethingNew"), "Check the error code and the inner exception" },
        { new AmazonServiceException("Unable to get IAM security credentials"), "Set or check the AWS credentials" },
        { new AmazonServiceException("boom") { StatusCode = HttpStatusCode.BadRequest }, "Check the error code" },
        { new AmazonClientException("no credentials"), "credentials of the client you supplied" },
        { new HttpRequestException("unreachable"), "network connection to AWS" },
        { new ObjectDisposedException("client"), "client that stays alive" },
        { new ResourceNotFoundException("boom"), "Check AWSSecretsManagerOptions.SecretName" },
        { new InternalServiceErrorException("boom"), "AWS service status" }
    };

    [Theory]
    [MemberData(nameof(Failures))]
    public void Aws_failure_says_how_to_fix_it_without_naming_a_masked_secret(Exception failure, string expectedHint)
    {
        // Arrange
        var client = Substitute.For<IAmazonSecretsManager>();
        client
            .GetSecretValueAsync(Arg.Any<GetSecretValueRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<GetSecretValueResponse>(failure));
        var logger = new TestLogger();
        var provider = CreateProvider(client, logger);

        // Act
        var act = () => provider.Load();

        // Assert
        var exception = act.Should().Throw<InvalidOperationException>().Which;
        exception.Message.Should().Contain(expectedHint).And.NotContain(SecretName);
        exception.InnerException.Should().BeSameAs(failure);
        logger.Messages.Last().Should().Contain(expectedHint).And.NotContain(SecretName);
    }

    [Fact]
    public void Client_that_cannot_be_created_fails_registration_with_a_hint()
    {
        // Arrange
        var failure = new AmazonClientException("No RegionEndpoint or ServiceURL configured");
        var logger = new TestLogger();

        // Act
        var act = () => new AWSSecretsManagerConfigurationSource(
            SecretName,
            () => throw failure,
            new AWSSecretsManagerOptions { MaskSecretNameInLogs = true },
            logger,
            new RecordingDelayStrategy());

        // Assert
        var exception = act.Should().Throw<InvalidOperationException>().Which;
        exception.Message.Should().Contain("Set the AWS region and credentials").And.NotContain(SecretName);
        exception.InnerException.Should().BeSameAs(failure);
        logger.Messages.Should().ContainSingle()
            .Which.Should().Contain("(AmazonClientException). Set the AWS region and credentials").And.NotContain(SecretName);
    }

    [Fact]
    public void Non_aws_error_while_creating_the_client_is_wrapped_with_a_hint()
    {
        // Arrange
        var failure = new ArgumentException("broken profile");
        var logger = new TestLogger();

        // Act
        var act = () => new AWSSecretsManagerConfigurationSource(
            SecretName,
            () => throw failure,
            new AWSSecretsManagerOptions { MaskSecretNameInLogs = true },
            logger,
            new RecordingDelayStrategy());

        // Assert
        var exception = act.Should().Throw<InvalidOperationException>().Which;
        exception.Message.Should().Contain("Set the AWS region and credentials").And.NotContain(SecretName);
        exception.InnerException.Should().BeSameAs(failure);
        logger.Messages.Should().ContainSingle()
            .Which.Should().Contain("(ArgumentException)").And.NotContain(SecretName);
    }

    [Fact]
    public void With_masking_off_a_failed_registration_logs_the_error_type_and_secret_name()
    {
        // Arrange
        var logger = new TestLogger();

        // Act
        var act = () => new AWSSecretsManagerConfigurationSource(
            SecretName,
            () => throw new AmazonClientException("no region"),
            new AWSSecretsManagerOptions(),
            logger,
            new RecordingDelayStrategy());

        // Assert
        act.Should().Throw<InvalidOperationException>();
        logger.Messages.Should().ContainSingle()
            .Which.Should().Contain("(AmazonClientException)").And.Contain(SecretName);
    }

    [Fact]
    public void Client_error_from_a_package_owned_client_says_to_set_up_a_client()
    {
        // Arrange
        var client = Substitute.For<IAmazonSecretsManager>();
        client
            .GetSecretValueAsync(Arg.Any<GetSecretValueRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<GetSecretValueResponse>(new AmazonClientException("no credentials")));
        var provider = new AWSSecretsManagerConfigurationProvider(new AWSSecretsManagerConfigurationSource(
            SecretName,
            () => client,
            new AWSSecretsManagerOptions(),
            logger: null,
            new RecordingDelayStrategy()));

        // Act
        var act = () => provider.Load();

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*Set the AWS region and credentials*");
    }

    [Fact]
    public void Disposed_object_with_a_package_owned_client_does_not_blame_a_supplied_client()
    {
        // Arrange
        var client = Substitute.For<IAmazonSecretsManager>();
        client
            .GetSecretValueAsync(Arg.Any<GetSecretValueRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<GetSecretValueResponse>(new ObjectDisposedException("handler")));
        var provider = new AWSSecretsManagerConfigurationProvider(new AWSSecretsManagerConfigurationSource(
            SecretName,
            () => client,
            new AWSSecretsManagerOptions(),
            logger: null,
            new RecordingDelayStrategy()));

        // Act
        var act = () => provider.Load();

        // Assert
        act.Should().Throw<InvalidOperationException>().Which.Message.Should()
            .Contain("Check the inner exception for details")
            .And.NotContain("already disposed");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Client_that_cannot_be_created_during_a_load_fails_with_a_hint(bool maskSecretName)
    {
        // Arrange: registration gets a client, the load does not.
        var failure = new AmazonServiceException("Unable to get IAM security credentials");
        var logger = new TestLogger();
        var calls = 0;
        var source = new AWSSecretsManagerConfigurationSource(
            SecretName,
            () => ++calls == 1 ? Substitute.For<IAmazonSecretsManager>() : throw failure,
            new AWSSecretsManagerOptions { MaskSecretNameInLogs = maskSecretName },
            logger,
            new RecordingDelayStrategy());
        var provider = new AWSSecretsManagerConfigurationProvider(source);

        // Act
        var act = () => provider.Load();

        // Assert
        var exception = act.Should().Throw<InvalidOperationException>().Which;
        exception.Message.Should().Contain("Set the AWS region and credentials");
        exception.InnerException.Should().BeSameAs(failure);
        var logged = logger.Messages.Should().ContainSingle().Which;
        logged.Should().Contain("(AmazonServiceException). Set the AWS region and credentials");
        logged.Contains(SecretName).Should().Be(!maskSecretName);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Failed_client_creation_logs_the_type_of_the_underlying_cause(bool duringLoad)
    {
        // Arrange: the client fails either at registration or on the later load.
        var failure = new AmazonServiceException("outer text", new HttpRequestException("inner text"));
        var logger = new TestLogger();
        var calls = 0;

        // Act
        var act = () => new AWSSecretsManagerConfigurationProvider(new AWSSecretsManagerConfigurationSource(
            SecretName,
            () => duringLoad && ++calls == 1 ? Substitute.For<IAmazonSecretsManager>() : throw failure,
            new AWSSecretsManagerOptions { MaskSecretNameInLogs = true },
            logger,
            new RecordingDelayStrategy())).Load();

        // Assert
        act.Should().Throw<InvalidOperationException>();
        logger.Messages.Should().ContainSingle()
            .Which.Should().Contain("(AmazonServiceException, caused by HttpRequestException)")
            .And.NotContain("outer text").And.NotContain("inner text");
    }

    [Theory]
    [InlineData("AccessDeniedException")]
    [InlineData(null)]
    public void With_masking_off_the_log_keeps_the_aws_message(string? errorCode)
    {
        // Arrange: an error response from AWS, and a failure that never got one.
        Exception failure = errorCode is null
            ? new HttpRequestException("the AWS text")
            : new AmazonSecretsManagerException("the AWS text") { ErrorCode = errorCode };
        var client = Substitute.For<IAmazonSecretsManager>();
        client
            .GetSecretValueAsync(Arg.Any<GetSecretValueRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<GetSecretValueResponse>(failure));
        var logger = new TestLogger();
        var provider = new AWSSecretsManagerConfigurationProvider(new AWSSecretsManagerConfigurationSource(
            SecretName, client, new AWSSecretsManagerOptions(), logger, new RecordingDelayStrategy(),
            disposeClient: false));

        // Act
        var act = () => provider.Load();

        // Assert
        act.Should().Throw<InvalidOperationException>();
        logger.Messages.Should().ContainSingle().Which.Should().Contain("the AWS text").And.Contain(SecretName);
    }

    [Fact]
    public void With_masking_on_the_log_names_the_type_of_the_cause()
    {
        // Arrange
        var failure = new HttpRequestException("outer text", new System.Net.Sockets.SocketException());
        var client = Substitute.For<IAmazonSecretsManager>();
        client
            .GetSecretValueAsync(Arg.Any<GetSecretValueRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<GetSecretValueResponse>(failure));
        var logger = new TestLogger();
        var provider = CreateProvider(client, logger);

        // Act
        var act = () => provider.Load();

        // Assert
        act.Should().Throw<InvalidOperationException>();
        logger.Messages.Should().ContainSingle()
            .Which.Should().Contain("(HttpRequestException, caused by SocketException)").And.NotContain("outer text");
    }

    [Fact]
    public void Exhausted_retries_name_the_aws_error_without_naming_a_masked_secret()
    {
        // Arrange
        var failure = new AmazonSecretsManagerException($"Rate exceeded for {SecretName}")
        {
            ErrorCode = "ThrottlingException",
            StatusCode = HttpStatusCode.BadRequest
        };
        var client = Substitute.For<IAmazonSecretsManager>();
        client
            .GetSecretValueAsync(Arg.Any<GetSecretValueRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<GetSecretValueResponse>(failure));
        var provider = CreateProvider(client, new TestLogger());

        // Act
        var act = () => provider.Load();

        // Assert
        var exception = act.Should().Throw<InvalidOperationException>().Which;
        exception.Message.Should()
            .Contain("after 3 attempts (AmazonSecretsManagerException, error code ThrottlingException, HTTP 400)")
            .And.Contain("whether AWS is limiting your requests")
            .And.NotContain(SecretName)
            .And.NotContain("Rate exceeded");
        exception.InnerException.Should().BeSameAs(failure);
    }

    [Fact]
    public void ConfigurationManager_throws_the_load_error_when_the_source_is_added()
    {
        // Arrange
        var client = Substitute.For<IAmazonSecretsManager>();
        client
            .GetSecretValueAsync(Arg.Any<GetSecretValueRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<GetSecretValueResponse>(Aws("AccessDeniedException")));
        using var manager = new ConfigurationManager();

        // Act
        var act = () => manager.AddAWSSecretsManager(SecretName, client);

        // Assert
        act.Should().Throw<InvalidOperationException>().WithInnerException<AmazonSecretsManagerException>();
    }

    [Theory]
    [InlineData(" \r\n", "Store a text value in the secret.")]
    [InlineData("{\"A\":hunter2}", "Correct the secret value at that position.")]
    [InlineData("\u00A0{\"A\":\"hunter2\"}", "U+00A0, which JSON does not allow; remove it.")]
    public void Bad_secret_text_logs_how_to_fix_it_without_the_value(string secretString, string expectedHint)
    {
        // Arrange
        var client = Substitute.For<IAmazonSecretsManager>();
        client
            .GetSecretValueAsync(Arg.Any<GetSecretValueRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new GetSecretValueResponse { SecretString = secretString }));
        var logger = new TestLogger();
        var provider = CreateProvider(client, logger);

        // Act
        var act = () => provider.Load();

        // Assert
        act.Should().Throw<InvalidOperationException>().Which.Message.Should().EndWith(expectedHint);
        logger.Messages.Should().ContainSingle()
            .Which.Should().EndWith(expectedHint).And.NotContain("hunter2").And.NotContain(SecretName);
    }

    [Fact]
    public void Blank_secret_name_says_what_to_pass()
    {
        // Act
        var act = () => new ConfigurationBuilder().AddAWSSecretsManager(" ");

        // Assert
        act.Should().Throw<ArgumentException>().WithMessage("*pass it as secretName, for example*");
    }

    private static AmazonSecretsManagerException Aws(string errorCode) => new("boom") { ErrorCode = errorCode };

    private static AWSSecretsManagerConfigurationProvider CreateProvider(IAmazonSecretsManager client, ILogger logger)
        => new(new AWSSecretsManagerConfigurationSource(
            SecretName,
            client,
            new AWSSecretsManagerOptions { MaskSecretNameInLogs = true },
            logger,
            new RecordingDelayStrategy(),
            disposeClient: false));
}
