namespace ProtectYou.API.Identity;

/// <summary>The <c>DevelopmentUser</c> configuration section: who the API acts as until authentication exists.</summary>
public sealed class DevelopmentUserOptions
{
    public const string SectionName = "DevelopmentUser";

    /// <summary>The <c>UserId</c> of an existing adjuster in <c>dbo.[User]</c>.</summary>
    public Guid? UserId { get; set; }
}
