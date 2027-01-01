using FluentAssertions;

namespace RF.AWSSecretsManager.Configuration.Tests;

/// <summary>How <see cref="AWSSecretsManagerOptions.GetMaskedSecretName"/> shortens a secret name.</summary>
public class SecretNameMaskingTests
{
    [Theory]
    [InlineData("", "***")]
    [InlineData("a", "***")]
    [InlineData("abcde", "***")]
    [InlineData("abcdef", "abc***ef")]
    public void Masked_name_shows_characters_only_when_the_name_is_longer_than_five(string name, string expected)
    {
        // Arrange
        var options = new AWSSecretsManagerOptions { MaskSecretNameInLogs = true };

        // Act
        var masked = options.GetMaskedSecretName(name);

        // Assert
        masked.Should().Be(expected);
    }

    [Fact]
    public void Unknown_mask_style_hides_the_whole_name()
    {
        // Arrange
        var options = new AWSSecretsManagerOptions
        {
            MaskSecretNameInLogs = true,
            SecretNameMaskStyle = (SecretNameMaskStyle)99
        };

        // Act
        var masked = options.GetMaskedSecretName("prod/myapp/db-password");

        // Assert
        masked.Should().Be("***");
    }

    [Fact]
    public void Name_is_unchanged_when_masking_is_off()
    {
        // Arrange
        var options = new AWSSecretsManagerOptions();

        // Act
        var masked = options.GetMaskedSecretName("abcde");

        // Assert
        masked.Should().Be("abcde");
    }
}
