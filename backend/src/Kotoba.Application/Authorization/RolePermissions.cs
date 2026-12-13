namespace Kotoba.Application.Authorization;

public static class RolePermissions
{
    public static IReadOnlyList<string> GetForRole(string roleName)
    {
        return roleName switch
        {
            RoleNames.Learner =>
            [
                Permissions.LearningUse,
                Permissions.AiUse
            ],

            RoleNames.Moderator =>
            [
                Permissions.LearningUse,
                Permissions.AiUse,
                Permissions.AiKnowledgeWrite,
                Permissions.ContentDraftWrite,
                Permissions.MediaUpload,
                Permissions.ContentImport,
                Permissions.ContentPublish
            ],

            RoleNames.Admin =>
            [
                Permissions.LearningUse,
                Permissions.AiUse,
                Permissions.AiKnowledgeWrite,
                Permissions.ContentDraftWrite,
                Permissions.MediaUpload,
                Permissions.ContentImport,
                Permissions.ContentSharedWrite,
                Permissions.ContentPublish,
                Permissions.ContentUnpublish,
                Permissions.ContentArchive,
                Permissions.UsersManage,
                Permissions.RolesManage
            ],

            _ => throw new ArgumentOutOfRangeException(
                nameof(roleName),
                roleName,
                "Unknown role.")
        };
    }
}