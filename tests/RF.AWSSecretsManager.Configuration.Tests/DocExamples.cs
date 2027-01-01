using Amazon;
using Amazon.SecretsManager;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace RF.AWSSecretsManager.Configuration.Tests;

/// <summary>
/// The calls shown in the XML documentation examples. Never run: it is enough that they compile, so that an
/// example cannot go stale without breaking the build. Keep in step with the <c>example</c> blocks in <c>src</c>.
/// </summary>
internal static class DocExamples
{
    internal static void Registration(IConfigurationBuilder builder, ILogger logger, ILoggerFactory loggerFactory)
    {
        var client = new AmazonSecretsManagerClient(RegionEndpoint.USEast1);

        builder.AddAWSSecretsManager("prod/myapp/settings");
        builder.AddAWSSecretsManager("prod/myapp/settings", logger);
        builder.AddAWSSecretsManager("prod/myapp/settings", loggerFactory);
        builder.AddAWSSecretsManager("prod/myapp/settings", loggerFactory, loggerCategoryName: "MyApp.Secrets");
        builder.AddAWSSecretsManager("prod/myapp/settings", loggerFactory,
            AWSSecretsManagerLoggerCategory.DefaultCategoryName);
        builder.AddAWSSecretsManager("prod/myapp/settings", client);
        builder.AddAWSSecretsManager("prod/myapp/settings", client, logger);
        builder.AddAWSSecretsManager("prod/myapp/settings", options => options.MaskSecretNameInLogs = true);
        builder.AddAWSSecretsManager(
            secretName: "prod/myapp/settings",
            client: client,
            configure: options => options.KeyPrefix = "Secrets",
            logger: logger);
        builder.AddAWSSecretsManager(options =>
        {
            options.SecretName = "prod/myapp/settings";
            options.Client = client;
            options.Logger = logger;
            options.LoggerFactory = loggerFactory;
            options.LoggerCategoryName = "MyApp.Secrets";
            options.MaskSecretNameInLogs = true;
            options.SecretNameMaskStyle = SecretNameMaskStyle.PrefixAndSuffix;
            options.PlaintextKey = "ConnectionStrings:Default";
            options.KeyPrefix = "Secrets";
        });
    }

    internal static void Plumbing(IConfigurationBuilder builder, IAmazonSecretsManager client)
    {
        var source = new AWSSecretsManagerConfigurationSource(
            "prod/myapp/settings", client, new AWSSecretsManagerOptions(), logger: null,
            new ThreadSleepDelayStrategy(), disposeClient: false);
        builder.Add(source);

        using var provider = new AWSSecretsManagerConfigurationProvider(source);
        provider.Load();
        provider.TryGet("Database:Password", out _);

        source.Build(builder).Load();
        source.DelayStrategy.Delay(1000);
        provider.Dispose();
    }

    internal static void Members(AWSSecretsManagerConfigurationSource source, ILoggerFactory loggerFactory)
    {
        _ = loggerFactory.CreateLogger(AWSSecretsManagerLoggerCategory.DefaultCategoryName);
        _ = source.SecretName;
        _ = source.SecretsManagerClient;
        _ = source.Logger;
        _ = source.Options.KeyPrefix;
        _ = source.DelayStrategy;

        var options = new AWSSecretsManagerOptions { MaskSecretNameInLogs = true };
        _ = options.GetMaskedSecretName("my/secret/name");
        _ = new AWSSecretsManagerOptions { SecretNameMaskStyle = SecretNameMaskStyle.PrefixAndSuffix };
        _ = SecretNameMaskStyle.PrefixAndSuffix;

        IDelayStrategy delayStrategy = new ThreadSleepDelayStrategy();
        delayStrategy.Delay(1000);
    }

    internal sealed class NoDelayStrategy : IDelayStrategy
    {
        public void Delay(int milliseconds) { }
    }
}
