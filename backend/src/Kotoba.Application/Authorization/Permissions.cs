namespace Kotoba.Application.Authorization;

public static class Permissions
{
    public const string ClaimType = "permission";

    public const string LearningUse = "learning.use";
    public const string AiUse = "ai.use";
    public const string AiKnowledgeWrite = "ai.knowledge.write";

    public const string ContentDraftWrite = "content.draft.write";
    public const string MediaUpload = "media.upload";
    public const string ContentImport = "content.import";
    public const string ContentSharedWrite = "content.shared.write";

    public const string ContentPublish = "content.publish";
    public const string ContentUnpublish = "content.unpublish";
    public const string ContentArchive = "content.archive";

    public const string UsersManage = "users.manage";
    public const string RolesManage = "roles.manage";

    public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(new[]
{
    LearningUse,
    AiUse,
    AiKnowledgeWrite,
    ContentDraftWrite,
    MediaUpload,
    ContentImport,
    ContentSharedWrite,
    ContentPublish,
    ContentUnpublish,
    ContentArchive,
    UsersManage,
    RolesManage
});
    public static bool IsKnown(string value)
    {
        return All.Contains(value, StringComparer.Ordinal);
    }
}
