using System.Text.Json;
using Lingual.Modules.AITutor.Contracts;
using Lingual.Modules.Gamification.Contracts;
using Lingual.Modules.Gamification.Contracts.DTOs;
using Lingual.Modules.Learning.Contracts;
using Lingual.Modules.Learning.Contracts.DTOs;
using Lingual.Modules.Learning.Domain;
using Lingual.Modules.Learning.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Lingual.Modules.Learning.Services;

public class SrsService(
    LearningDbContext dbContext,
    IGamificationService gamificationService,
    ILogger<SrsService> logger,
    IAiQuotaService? aiQuotaService = null) : ISrsService
{
    private static readonly Guid DemoUserId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private const int StandardReviewXp = 20;

    public async Task<ReviewSubmissionResultDto> SubmitReviewAsync(
        ReviewSubmissionRequestDto request,
        Guid? userId,
        CancellationToken cancellationToken = default)
    {
        if (!userId.HasValue)
        {
            // Người dùng chưa đăng nhập: chế độ học thử không tích lũy điểm XP hay lưu vào thẻ học cố định
            return new ReviewSubmissionResultDto(Saved: false, Xp: 0, NextDueAt: request.NextDueAt);
        }

        var effectiveUserId = userId.Value;
        var vocabGuid = Guid.Parse(request.VocabularyId!);
        var nowUtc = DateTime.UtcNow;
        var effectiveQuality = ResolveQuality(request.Quality, request.Rating);

        // 1. Tính toán SM-2 hoàn toàn phía server và cập nhật srs_cards
        bool isEligibleForXp = true;
        DateTime computedNextDue = nowUtc.AddDays(1);
        try
        {
            var srsCard = await dbContext.SrsCards
                .AsTracking()
                .FirstOrDefaultAsync(s => s.UserId == effectiveUserId && s.VocabularyId == vocabGuid, cancellationToken);

            isEligibleForXp = srsCard == null || srsCard.NextDueAt <= nowUtc;
            var (reps, intervalDays, easeFactor, nextDueAt) = ComputeSm2(
                srsCard?.Repetitions ?? 0,
                srsCard?.IntervalDays ?? 0m,
                srsCard?.EaseFactor ?? 2.5m,
                effectiveQuality,
                nowUtc);
            computedNextDue = nextDueAt;

            var newHistoryItem = new
            {
                rating = request.Rating,
                quality = effectiveQuality,
                reviewed_at = nowUtc,
                time_spent_ms = request.TimeSpentMs
            };

            if (srsCard == null)
            {
                srsCard = new SrsCard
                {
                    UserId = effectiveUserId,
                    VocabularyId = vocabGuid,
                    Repetitions = reps,
                    IntervalDays = intervalDays,
                    EaseFactor = easeFactor,
                    NextDueAt = nextDueAt,
                    LastReviewedAt = nowUtc,
                    Lapses = effectiveQuality < 3 ? 1 : 0,
                    ReviewHistory = JsonSerializer.Serialize(new[] { newHistoryItem })
                };
                dbContext.SrsCards.Add(srsCard);
            }
            else
            {
                srsCard.Repetitions = reps;
                srsCard.IntervalDays = intervalDays;
                srsCard.EaseFactor = easeFactor;
                srsCard.NextDueAt = nextDueAt;
                srsCard.LastReviewedAt = nowUtc;
                if (effectiveQuality < 3)
                {
                    srsCard.Lapses += 1;
                }

                var history = JsonSerializer.Deserialize<List<object>>(srsCard.ReviewHistory) ?? new List<object>();
                history.Add(newHistoryItem);
                if (history.Count > 50)
                {
                    history = history.Skip(history.Count - 50).ToList();
                }
                srsCard.ReviewHistory = JsonSerializer.Serialize(history);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể lưu cập nhật thẻ nhớ srs_cards cho user {UserId}, vocab {VocabId}", effectiveUserId, vocabGuid);
        }

        // 2. Chỉ thưởng XP khi thẻ mới hoặc đến hạn, khóa idempotency theo ngày (GMT+7) chống replay
        var (todayVn, todayStartUtc) = GetVietnamTodayBoundsUtc();
        var awardedXp = 0;
        if (isEligibleForXp)
        {
            var serverIdemKey = $"srs_review_{effectiveUserId:N}_{vocabGuid:N}_{todayVn:yyyyMMdd}";
            var awardResult = await gamificationService.AwardXpAsync(new AwardXpRequest(
                UserId: effectiveUserId,
                SourceType: "srs_review",
                XpDelta: StandardReviewXp,
                SourceId: vocabGuid,
                IdempotencyKey: serverIdemKey,
                Metadata: null), cancellationToken);

            awardedXp = awardResult.AlreadyAwarded ? 0 : StandardReviewXp;
        }

        // 3. Thưởng +1 lượt AI khi mốc ôn tập >= 5 thẻ trong ngày (GMT+7), tính 100% từ bảng srs_cards trên server
        if (aiQuotaService != null)
        {
            try
            {
                var reviewedTodayCount = await dbContext.SrsCards
                    .AsNoTracking()
                    .CountAsync(s => s.UserId == effectiveUserId && s.LastReviewedAt != null && s.LastReviewedAt >= todayStartUtc, cancellationToken);

                if (reviewedTodayCount >= 5)
                {
                    var milestone = reviewedTodayCount / 5;
                    await aiQuotaService.GrantBonusCreditsAsync(
                        userId: effectiveUserId,
                        amount: 1,
                        reason: "reward_flashcard",
                        idempotencyKey: $"reward_flashcard_{effectiveUserId:N}_{todayVn:yyyyMMdd}_m{milestone}",
                        cancellationToken: cancellationToken);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Không thể cộng lượt AI thưởng sau ôn tập SRS cho user {UserId}", effectiveUserId);
            }
        }

        return new ReviewSubmissionResultDto(Saved: true, Xp: awardedXp, NextDueAt: new DateTimeOffset(computedNextDue, TimeSpan.Zero));
    }

    private static int ResolveQuality(int quality, string? rating)
    {
        if (quality > 0 && quality <= 5) return quality;
        return rating?.Trim().ToLowerInvariant() switch
        {
            "again" => 1,
            "hard" => 3,
            "good" => 4,
            "easy" => 5,
            _ => Math.Clamp(quality, 0, 5)
        };
    }

    private static (int Repetitions, decimal IntervalDays, decimal EaseFactor, DateTime NextDueAt) ComputeSm2(
        int prevReps,
        decimal prevInterval,
        decimal prevEase,
        int quality,
        DateTime nowUtc)
    {
        var baseEase = prevEase >= 1.3m && prevEase <= 3.0m ? prevEase : 2.5m;
        int newReps;
        decimal newInterval;
        if (quality < 3)
        {
            newReps = 0;
            newInterval = 1m;
        }
        else
        {
            newReps = Math.Max(0, prevReps) + 1;
            newInterval = newReps == 1
                ? 1m
                : newReps == 2
                    ? 6m
                    : Math.Max(1m, Math.Round(Math.Max(1m, prevInterval) * baseEase));
        }

        decimal qDiff = 5 - Math.Clamp(quality, 0, 5);
        decimal newEase = Math.Clamp(baseEase + (0.1m - qDiff * (0.08m + qDiff * 0.02m)), 1.3m, 3.0m);
        return (newReps, newInterval, newEase, nowUtc.AddDays((double)newInterval));
    }

    private static (DateOnly TodayVn, DateTime TodayStartUtc) GetVietnamTodayBoundsUtc()
    {
        TimeZoneInfo tz;
        try { tz = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time"); }
        catch (TimeZoneNotFoundException)
        {
            try { tz = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh"); }
            catch (TimeZoneNotFoundException) { tz = TimeZoneInfo.CreateCustomTimeZone("Asia/Ho_Chi_Minh", TimeSpan.FromHours(7), "ICT", "ICT"); }
        }
        var vnNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        var todayVn = DateOnly.FromDateTime(vnNow);
        var vnStart = todayVn.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return (todayVn, TimeZoneInfo.ConvertTimeToUtc(vnStart, tz));
    }

    public async Task<SrsDueCardsResponseDto> GetDueCardsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        try
        {
            var dueCards = await dbContext.SrsCards
                .AsNoTracking()
                .Include(s => s.VocabularyItem)
                .Where(s => s.UserId == userId && s.NextDueAt <= now && s.SuspendedAt == null)
                .OrderBy(s => s.NextDueAt)
                .Take(50)
                .Select(s => new SrsDueCardDto(
                    s.VocabularyId,
                    s.VocabularyItem != null ? s.VocabularyItem.Term : string.Empty,
                    s.VocabularyItem != null ? s.VocabularyItem.Meaning : string.Empty,
                    s.VocabularyItem != null ? s.VocabularyItem.Ipa : null,
                    s.Repetitions,
                    s.IntervalDays,
                    s.EaseFactor,
                    s.NextDueAt))
                .ToListAsync(cancellationToken);

            return new SrsDueCardsResponseDto(dueCards.Count, dueCards);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi khi lấy danh sách thẻ đến hạn ôn tập của user {UserId}", userId);
            return new SrsDueCardsResponseDto(0, Array.Empty<SrsDueCardDto>());
        }
    }
}
