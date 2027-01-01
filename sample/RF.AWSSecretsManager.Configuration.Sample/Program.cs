using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using RF.AWSSecretsManager.Configuration;

// Minimal sample demonstrating how to use the RF.AWSSecretsManager.Configuration package
// to load configuration from AWS Secrets Manager.
//
// The secret name is read from appsettings.json (AWSSecretsManager:SecretName) or,
// if empty, from the AWS_SAMPLE_SECRET_NAME environment variable. This keeps
// "dotnet run" safe when neither is set.

var bootstrapConfig = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: true)
    .Build();

var secretName = bootstrapConfig["AWSSecretsManager:SecretName"];
if (string.IsNullOrWhiteSpace(secretName))
{
    secretName = Environment.GetEnvironmentVariable("AWS_SAMPLE_SECRET_NAME");
}

if (string.IsNullOrWhiteSpace(secretName))
{
    Console.WriteLine("AWS Secrets Manager sample");
    Console.WriteLine("----------------------------------------------------");
    Console.WriteLine("Set the secret name in appsettings.json:");
    Console.WriteLine("  \"AWSSecretsManager\": { \"SecretName\": \"my/secret/name\" }");
    Console.WriteLine();
    Console.WriteLine("Or set the AWS_SAMPLE_SECRET_NAME environment variable.");
    Console.WriteLine();
    Console.WriteLine("AWS credentials and region are resolved using the");
    Console.WriteLine("default AWS SDK credential/region chain (environment");
    Console.WriteLine("variables, shared credentials file, IAM role, etc.).");
    Console.WriteLine();
    Console.WriteLine("Example JSON stored in the secret:");
    Console.WriteLine("{");
    Console.WriteLine("  \"ConnectionStrings\": {");
    Console.WriteLine("    \"Database\": \"Server=my;Database=db;User Id=u;Password=p\"");
    Console.WriteLine("  },");
    Console.WriteLine("  \"MySetting\": \"Some value\"");
    Console.WriteLine("}");
    Console.WriteLine();
    Console.WriteLine("A plaintext secret (a single value, not JSON) works too. It is loaded");
    Console.WriteLine("under one key: the last part of the secret name, e.g. the secret");
    Console.WriteLine("\"my/secret/name\" is read with configuration[\"name\"].");
    return;
}

using var loggerFactory = LoggerFactory.Create(builder =>
{
    builder
        .SetMinimumLevel(LogLevel.Information)
        .AddSimpleConsole(options =>
        {
            options.SingleLine = true;
            options.TimestampFormat = "HH:mm:ss ";
        });
});

var logger = loggerFactory.CreateLogger("Sample");

// To keep the secret's keys in their own section, set a prefix such as "Secrets".
string? keyPrefix = null;

// Build configuration with appsettings.json and AWS Secrets Manager.
// Everything is set on the options. The ILoggerFactory makes the provider log with a dedicated
// category (DI-friendly). No client is set, so the default AWS SDK client is used.
IConfiguration configuration;
try
{
    var configurationBuilder = new ConfigurationBuilder()
        .AddJsonFile("appsettings.json", optional: true)
        .AddAWSSecretsManager(options =>
        {
            options.SecretName = secretName;
            options.MaskSecretNameInLogs = true;
            options.LoggerFactory = loggerFactory;
            options.LoggerCategoryName = "Sample.AwsSecrets";
            options.KeyPrefix = keyPrefix;
        });

    configuration = configurationBuilder.Build();
}
catch (InvalidOperationException ex)
{
    // Every load error lands here, and its message says how to fix the problem. For an AWS error, the original
    // exception is ex.InnerException. Only its type is printed: its message can name the secret.
    Console.WriteLine(ex.Message);
    if (ex.InnerException is { } inner)
    {
        Console.WriteLine($"Inner exception: {inner.GetType().Name}");
    }

    Environment.ExitCode = 1;
    return;
}

// Read a value from configuration. If your secret JSON contains a value like:
// { "MySetting": "Some value" } then this will print "Some value".
// (A plaintext secret has a single key instead: the last part of the secret name,
// or the key you set with options.PlaintextKey.)
// With a prefix, the key is under that section, for example "Secrets:MySetting".
var mySettingKey = keyPrefix is null ? "MySetting" : ConfigurationPath.Combine(keyPrefix, "MySetting");
var mySetting = configuration[mySettingKey] ?? "(null)";

logger.LogInformation("MySetting from configuration: {Value}", mySetting);

Console.WriteLine("Configuration loaded successfully. Press ENTER to exit.");
Console.ReadLine();

