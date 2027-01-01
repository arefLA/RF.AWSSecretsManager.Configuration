using Amazon.SecretsManager;
using Microsoft.Extensions.Logging;

namespace RF.AWSSecretsManager.Configuration;

/// <summary>
/// Options controlling how AWS Secrets Manager configuration is loaded and logged.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="SecretName"/>, <see cref="Client"/>, <see cref="Logger"/>, <see cref="LoggerFactory"/> and
/// <see cref="LoggerCategoryName"/> are read only by the <c>AddAWSSecretsManager</c> extension methods, which use
/// them to build the configuration source. A source created directly through the
/// <see cref="AWSSecretsManagerConfigurationSource"/> constructor takes those values from its constructor
/// arguments and ignores these five properties.
/// </para>
/// <para>
/// When no client is supplied, <see cref="Client"/> stays <c>null</c> and the package creates its own clients:
/// each load of the secret uses one and disposes it when the load ends. One more client is created at
/// registration, so that a missing region fails early (missing credentials may only fail when the secret is
/// loaded); it is available from
/// <see cref="AWSSecretsManagerConfigurationSource.SecretsManagerClient"/>, is not used for loading and is
/// never disposed by the package. If your code needs a client as well, prefer to create one yourself and set
/// <see cref="Client"/>; a supplied client is used for every load and is never disposed by this package.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// builder.AddAWSSecretsManager(options =&gt;
/// {
///     options.SecretName = "prod/myapp/settings";
///     options.KeyPrefix = "Secrets";
/// });
/// </code>
/// </example>
public sealed class AWSSecretsManagerOptions
{
    /// <summary>
    /// Gets or sets the name (or ARN) of the secret to load. Required.
    /// </summary>
    /// <remarks>
    /// Overloads of <c>AddAWSSecretsManager</c> that take a <c>secretName</c> parameter set this for you. The
    /// configure delegate runs after the parameters are applied, so a value it sets here replaces the parameter.
    /// </remarks>
    /// <example>
    /// <code>
    /// builder.AddAWSSecretsManager(options =&gt; options.SecretName = "prod/myapp/settings");
    /// </code>
    /// </example>
    public string? SecretName { get; set; }

    /// <summary>
    /// Gets or sets the AWS Secrets Manager client to use.
    /// </summary>
    /// <remarks>
    /// When <c>null</c>, clients are created with the default AWS SDK configuration. Each load of the secret
    /// uses one client and disposes it when the load ends. A client you supply is used for every load and is
    /// never disposed by this package.
    /// </remarks>
    /// <example>
    /// <code>
    /// builder.AddAWSSecretsManager(options =&gt;
    /// {
    ///     options.SecretName = "prod/myapp/settings";
    ///     options.Client = new AmazonSecretsManagerClient(RegionEndpoint.USEast1);
    /// });
    /// </code>
    /// </example>
    public IAmazonSecretsManager? Client { get; set; }

    /// <summary>
    /// Gets or sets the logger to use. When <c>null</c>, <see cref="LoggerFactory"/> is used if set; otherwise
    /// logging is disabled.
    /// </summary>
    /// <example>
    /// <code>
    /// builder.AddAWSSecretsManager(options =&gt;
    /// {
    ///     options.SecretName = "prod/myapp/settings";
    ///     options.Logger = logger;
    /// });
    /// </code>
    /// </example>
    public ILogger? Logger { get; set; }

    /// <summary>
    /// Gets or sets the logger factory used to create a logger when <see cref="Logger"/> is <c>null</c>.
    /// </summary>
    /// <example>
    /// <code>
    /// builder.AddAWSSecretsManager(options =&gt;
    /// {
    ///     options.SecretName = "prod/myapp/settings";
    ///     options.LoggerFactory = loggerFactory;
    /// });
    /// </code>
    /// </example>
    public ILoggerFactory? LoggerFactory { get; set; }

    /// <summary>
    /// Gets or sets the category name used when a logger is created from <see cref="LoggerFactory"/>.
    /// When <c>null</c> or whitespace, <see cref="AWSSecretsManagerLoggerCategory.DefaultCategoryName"/> is used.
    /// </summary>
    /// <example>
    /// <code>
    /// builder.AddAWSSecretsManager(options =&gt;
    /// {
    ///     options.SecretName = "prod/myapp/settings";
    ///     options.LoggerFactory = loggerFactory;
    ///     options.LoggerCategoryName = "MyApp.Secrets";
    /// });
    /// </code>
    /// </example>
    public string? LoggerCategoryName { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the secret name should be masked in logs.
    /// </summary>
    /// <remarks>
    /// When <c>true</c>, the <see cref="SecretNameMaskStyle"/> is used to mask the secret name, and AWS
    /// exceptions are not passed to the logger (their messages can name the secret). Whether or not masking is
    /// enabled, every log entry for an error reply from AWS (not found, transient retry, retries exhausted, other errors) carries
    /// the exception type and AWS error code, plus the HTTP status and request id when AWS supplied them and
    /// the type (not the message) of the inner exception when there is one, so
    /// the failure stays diagnosable without the exception. Exceptions thrown to the caller keep the AWS
    /// exception as their inner exception, which may still name the secret. The actual secret value is never logged regardless of this setting.
    /// </remarks>
    /// <example>
    /// <code>
    /// builder.AddAWSSecretsManager(options =&gt;
    /// {
    ///     options.SecretName = "prod/myapp/settings";
    ///     options.MaskSecretNameInLogs = true;
    /// });
    /// </code>
    /// </example>
    public bool MaskSecretNameInLogs { get; set; }

    /// <summary>
    /// Gets or sets the masking style used when <see cref="MaskSecretNameInLogs"/> is enabled.
    /// </summary>
    /// <example>
    /// <code>
    /// builder.AddAWSSecretsManager(options =&gt;
    /// {
    ///     options.SecretName = "prod/myapp/settings";
    ///     options.MaskSecretNameInLogs = true;
    ///     options.SecretNameMaskStyle = SecretNameMaskStyle.PrefixAndSuffix;
    /// });
    /// </code>
    /// </example>
    public SecretNameMaskStyle SecretNameMaskStyle { get; set; } = SecretNameMaskStyle.PrefixAndSuffix;

    /// <summary>
    /// Gets or sets the configuration key used when the secret is a single plaintext value rather than a JSON object.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A secret whose first significant character (ignoring whitespace and a leading byte-order mark) is not
    /// <c>{</c> or <c>[</c> is loaded as one configuration entry holding the secret text exactly as stored.
    /// When this property is <c>null</c> or whitespace, the key is the last <c>/</c>-separated segment of the
    /// secret name (for example <c>prod/myapp/db-password</c> becomes <c>db-password</c>). The name AWS returns
    /// with the secret is used when available, so a secret requested by ARN still gets a readable key;
    /// otherwise the requested secret id is used. A name that ends in <c>/</c> has no last segment, so the
    /// whole name is used as the key.
    /// </para>
    /// <para>
    /// The byte-order mark is skipped only to decide whether the secret is JSON or plaintext. A JSON secret
    /// that starts with a byte-order mark is still not supported: it fails startup as invalid JSON. Save such a
    /// secret without the byte-order mark.
    /// </para>
    /// <para>
    /// Set this to choose the key yourself, including hierarchical keys such as <c>ConnectionStrings:Default</c>.
    /// Whitespace around the key and around each <c>:</c> segment is removed, so
    /// <c>"ConnectionStrings : Default"</c> is stored as <c>ConnectionStrings:Default</c>. A key with an empty
    /// <c>:</c> segment (such as <c>:A</c>, <c>A:</c> or <c>A::B</c>) is rejected with an
    /// <see cref="InvalidOperationException"/> when configuration is loaded. A valid key has no effect on JSON
    /// secrets.
    /// </para>
    /// <para>
    /// Two plaintext secrets whose names end in the same segment (for example <c>a/password</c> and
    /// <c>b/password</c>) produce the same derived key, and the one added later wins; set this property or
    /// <see cref="KeyPrefix"/> to keep them apart.
    /// </para>
    /// <para>
    /// A plaintext value that itself starts with <c>{</c> or <c>[</c> is treated as JSON. It fails startup when
    /// it is not valid JSON; when it happens to be valid JSON it is not loaded as a value either: <c>{}</c> or
    /// <c>[1]</c> produce no configuration keys and no error, and <c>{"a":1}</c> produces the key <c>a</c>.
    /// Store such a value inside a JSON object instead. Keep this in mind for rotated passwords: generated
    /// passwords can begin with either character unless those characters are excluded.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// builder.AddAWSSecretsManager(options =&gt;
    /// {
    ///     options.SecretName = "prod/myapp/settings";
    ///     options.PlaintextKey = "ConnectionStrings:Default";
    /// });
    /// </code>
    /// </example>
    public string? PlaintextKey { get; set; }

    /// <summary>
    /// Gets or sets the configuration section that every key from the secret is placed under. When <c>null</c>,
    /// empty or whitespace (the default), keys are loaded without a prefix.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The value is a section name, not text glued to the key: the trailing <c>:</c> is optional, so
    /// <c>Secrets</c> and <c>Secrets:</c> both turn <c>Database:Password</c> into
    /// <c>Secrets:Database:Password</c>. It can be nested, such as <c>App:Secrets</c>, and whitespace around
    /// each <c>:</c> segment is removed.
    /// </para>
    /// <para>
    /// It applies to JSON keys and to the key of a plaintext secret. A value with any other empty <c>:</c>
    /// segment (such as <c>:A</c>, <c>A::B</c> or <c>:</c>) is rejected with an
    /// <see cref="InvalidOperationException"/> when configuration is loaded.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// builder.AddAWSSecretsManager(options =&gt;
    /// {
    ///     options.SecretName = "prod/myapp/settings";
    ///     options.KeyPrefix = "Secrets";
    /// });
    /// </code>
    /// </example>
    public string? KeyPrefix { get; set; }

    /// <summary>
    /// Masks the specified secret name according to the current options.
    /// </summary>
    /// <param name="secretName">The secret name to mask.</param>
    /// <returns>The masked secret name if masking is enabled; otherwise the original secret name.</returns>
    /// <example>
    /// <code>
    /// var options = new AWSSecretsManagerOptions { MaskSecretNameInLogs = true };
    /// var masked = options.GetMaskedSecretName("my/secret/name"); // "my/***me"
    /// </code>
    /// </example>
    public string GetMaskedSecretName(string secretName)
    {
        if (!MaskSecretNameInLogs)
        {
            return secretName;
        }

        return SecretNameMaskStyle switch
        {
            SecretNameMaskStyle.PrefixAndSuffix => MaskPrefixAndSuffix(secretName),
            _ => "***"
        };
    }

    private static string MaskPrefixAndSuffix(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "***";
        }

        // Show first 3 and last 2 characters when possible.
        const int prefixLength = 3;
        const int suffixLength = 2;

        if (value.Length <= prefixLength + suffixLength)
        {
            return "***";
        }

        var prefix = value[..prefixLength];
        var suffix = value[^suffixLength..];
        return $"{prefix}***{suffix}";
    }
}

/// <summary>
/// Defines how secret names are masked when written to logs.
/// </summary>
/// <example>
/// <code>
/// var options = new AWSSecretsManagerOptions { SecretNameMaskStyle = SecretNameMaskStyle.PrefixAndSuffix };
/// </code>
/// </example>
public enum SecretNameMaskStyle
{
    /// <summary>
    /// Masks the secret name by showing the first three and last two characters, with <c>***</c> in the middle.
    /// </summary>
    /// <example>
    /// <code>
    /// var style = SecretNameMaskStyle.PrefixAndSuffix; // "my/secret/name" is logged as "my/***me"
    /// </code>
    /// </example>
    PrefixAndSuffix = 0
}

