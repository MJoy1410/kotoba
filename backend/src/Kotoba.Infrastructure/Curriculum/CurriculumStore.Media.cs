using Kotoba.Application.Authorization;
using Kotoba.Application.Curriculum;
using Kotoba.Application.Media;
using Kotoba.Domain.Curriculum;
using Kotoba.Domain.Media;
using Microsoft.EntityFrameworkCore;

namespace Kotoba.Infrastructure.Curriculum;

public sealed partial class CurriculumStore
{
    public async Task<CurriculumResult> UploadAsync(CurriculumActor actor, Stream stream, string name, string kind, CancellationToken ct)
    {
        await using (var gateTransaction = await db.Database.BeginTransactionAsync(ct))
        {
            var gate = await AuthorizeAsync(actor, Permissions.MediaUpload, false, ct);
            if (gate.Error is not null) return gate;
            await gateTransaction.CommitAsync(ct);
        }
        StoredMedia file;
        try { file = await mediaFiles.SaveAsync(stream, name, kind, ct); }
        catch (MediaFileException ex) { return new(Error: ex.Code); }
        var committed = false;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var gate = await AuthorizeAsync(actor, Permissions.MediaUpload, false, ct);
            if (gate.Error is not null) return gate;
            var asset = new MediaAsset { UploadedBy = actor.Id, OriginalName = name, Kind = kind, StorageKey = file.StorageKey, ContentType = file.ContentType, ByteSize = file.ByteSize, Sha256 = file.Sha256 };
            db.MediaAssets.Add(asset);
            var result = await PersistAsync(MediaViewOf(asset), ct); committed = result.Error is null;
            return result;
        }
        finally { if (!committed) mediaFiles.Remove(file.StorageKey); }
    }
    public async Task<CurriculumResult> MediaListAsync(CurriculumActor actor, CurriculumQuery query, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, Permissions.MediaUpload, false, ct);
        if (gate.Error is not null) return gate;
        var source = db.MediaAssets.AsNoTracking().Where(a => a.ArchivedAt == null && ((bool)gate.Value! || a.UploadedBy == actor.Id));
        if (query.Kind is not null) source = source.Where(a => a.Kind == query.Kind);
        var total = await source.CountAsync(ct);
        var rows = await source.OrderByDescending(a => a.CreatedAt).ThenBy(a => a.Id).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToArrayAsync(ct);
        await tx.CommitAsync(ct);
        return new(new CurriculumPage<MediaView>(rows.Select(MediaViewOf).ToArray(), query.Page, query.PageSize, total));
    }
    public async Task<CurriculumResult> MediaAsync(CurriculumActor actor, Guid id, bool editorial, bool download, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, editorial ? Permissions.MediaUpload : Permissions.LearningUse, false, ct);
        if (gate.Error is not null) return gate;
        var row = await db.MediaAssets.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id && a.ArchivedAt == null, ct);
        if (row is null || (editorial ? gate.Value is not true && row.UploadedBy != actor.Id : row.Kind == "ImportFile" || !await VisibleMediaIds().ContainsAsync(id, ct))) return Error("not_found");
        var file = download ? mediaFiles.Open(row.StorageKey) : null;
        if (download && file is null) return Error("not_found");
        await tx.CommitAsync(ct);
        return new(download ? new MediaDownload(file!, row.ContentType, row.OriginalName) : MediaViewOf(row));
    }
    private IQueryable<Guid> VisibleMediaIds()
    {
        var lessons = from l in db.Lessons join c in db.Courses on l.CourseId equals c.Id where l.Status == ContentStatus.Published && l.ArchivedAt == null && c.Status == ContentStatus.Published && c.ArchivedAt == null select l.Id;
        var kanji = from l in db.KanjiLessons join c in db.Courses on l.CourseId equals c.Id where l.Status == ContentStatus.Published && l.ArchivedAt == null && c.Status == ContentStatus.Published && c.ArchivedAt == null select l.Id;
        return db.DocumentAttachments.Where(d => d.LessonId != null && lessons.Contains(d.LessonId.Value) || d.KanjiLessonId != null && kanji.Contains(d.KanjiLessonId.Value)).Select(d => d.AssetId)
            .Union(db.LessonAudioTracks.Where(a => lessons.Contains(a.LessonId)).Select(a => a.AssetId));
    }
    public async Task<CurriculumResult> LessonMediaAsync(Guid id, bool kanji, bool editorial, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var parent = await MediaParent(id, kanji, ct);
        if (parent is null || !editorial && (parent.Status != ContentStatus.Published || parent.ArchivedAt != null || parent.Course.Status != ContentStatus.Published || parent.Course.ArchivedAt != null)) return Error("not_found");
        var view = await MediaContent(id, kanji, parent.Version, ct); await tx.CommitAsync(ct); return new(view);
    }
    public async Task<CurriculumResult> SaveLessonMediaAsync(CurriculumActor actor, Guid id, bool kanji, MediaInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, Permissions.MediaUpload, false, ct);
        if (gate.Error is not null) return gate;
        var draft = await AuthorizeAsync(actor, Permissions.ContentDraftWrite, false, ct);
        if (draft.Error is not null) return draft;
        var parent = await MediaParent(id, kanji, ct);
        if (parent is null) return Error("not_found");
        if (parent.Version != input.Version) return Error("changed");
        if (parent.ArchivedAt != null || parent.Course.ArchivedAt != null) return Error("archived");
        if (parent.Status == ContentStatus.Published && gate.Value is not true) return Error("forbidden");
        var documents = input.Documents!; var audio = input.Audio!;
        var assetIds = documents.Select(d => d.AssetId).Concat(audio.Select(a => a.AssetId)).Distinct().ToArray();
        var assets = await db.MediaAssets.Where(a => assetIds.Contains(a.Id) && a.ArchivedAt == null).ToDictionaryAsync(a => a.Id, ct);
        var oldDocuments = await db.DocumentAttachments.Where(d => kanji ? d.KanjiLessonId == id : d.LessonId == id).ToArrayAsync(ct);
        var oldAudio = kanji ? [] : await db.LessonAudioTracks.Where(a => a.LessonId == id).ToArrayAsync(ct);
        var existing = oldDocuments.Select(d => d.AssetId).Concat(oldAudio.Select(a => a.AssetId)).ToHashSet();
        if (assets.Count != assetIds.Length || assets.Values.Any(a => gate.Value is not true && a.UploadedBy != actor.Id && !existing.Contains(a.Id))
            || documents.Any(d => assets[d.AssetId].Kind != "Pdf" || assets[d.AssetId].PageCount is int pages && d.PageEnd > pages)
            || audio.Any(a => assets[a.AssetId].Kind != "Audio")) return Error("media_target");
        db.DocumentAttachments.RemoveRange(oldDocuments); db.LessonAudioTracks.RemoveRange(oldAudio);
        await db.SaveChangesAsync(ct);
        db.DocumentAttachments.AddRange(documents.Select(d => new DocumentAttachment { LessonId = kanji ? null : id, KanjiLessonId = kanji ? id : null, AssetId = d.AssetId, Title = d.Title!.Trim(), PageStart = d.PageStart, PageEnd = d.PageEnd, SortOrder = d.SortOrder }));
        db.LessonAudioTracks.AddRange(audio.Select(a => new LessonAudioTrack { LessonId = id, AssetId = a.AssetId, Title = a.Title!.Trim(), TranscriptJa = a.TranscriptJa, TranslationVi = a.TranslationVi, SortOrder = a.SortOrder }));
        var version = Guid.NewGuid();
        if (kanji) { var lesson = await db.KanjiLessons.SingleAsync(l => l.Id == id, ct); lesson.Version = version; lesson.UpdatedAt = DateTime.UtcNow; }
        else { var lesson = await db.Lessons.SingleAsync(l => l.Id == id, ct); lesson.Version = version; lesson.UpdatedAt = DateTime.UtcNow; }
        await db.SaveChangesAsync(ct);
        var view = await MediaContent(id, kanji, version, ct); await tx.CommitAsync(ct); return new(view);
    }
    private sealed record MediaParentView(Guid Version, ContentStatus Status, DateTime? ArchivedAt, Course Course);
    private async Task<MediaParentView?> MediaParent(Guid id, bool kanji, CancellationToken ct)
    {
        if (kanji) return await (from l in db.KanjiLessons join c in db.Courses on l.CourseId equals c.Id where l.Id == id select new MediaParentView(l.Version, l.Status, l.ArchivedAt, c)).SingleOrDefaultAsync(ct);
        return await (from l in db.Lessons join c in db.Courses on l.CourseId equals c.Id where l.Id == id select new MediaParentView(l.Version, l.Status, l.ArchivedAt, c)).SingleOrDefaultAsync(ct);
    }
    private async Task<LessonMediaView> MediaContent(Guid id, bool kanji, Guid version, CancellationToken ct)
    {
        var documents = await (from d in db.DocumentAttachments.AsNoTracking() join a in db.MediaAssets.AsNoTracking() on d.AssetId equals a.Id where (kanji ? d.KanjiLessonId == id : d.LessonId == id) && a.ArchivedAt == null orderby d.SortOrder select new { d, a }).ToArrayAsync(ct);
        var audio = kanji ? [] : await (from t in db.LessonAudioTracks.AsNoTracking() join a in db.MediaAssets.AsNoTracking() on t.AssetId equals a.Id where t.LessonId == id && a.ArchivedAt == null orderby t.SortOrder select new { t, a }).ToArrayAsync(ct);
        return new(version, documents.Select(x => new DocumentView(x.d.Id, MediaViewOf(x.a), x.d.Title, x.d.PageStart, x.d.PageEnd, x.d.SortOrder)).ToArray(), audio.Select(x => new AudioView(x.t.Id, MediaViewOf(x.a), x.t.Title, x.t.TranscriptJa, x.t.TranslationVi, x.t.SortOrder)).ToArray());
    }
    private static MediaView MediaViewOf(MediaAsset a) => new(a.Id, a.Kind, a.OriginalName, a.ContentType, a.ByteSize, a.Sha256, a.DurationSeconds, a.PageCount, a.CreatedAt);
}
