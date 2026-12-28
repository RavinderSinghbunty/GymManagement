namespace GymManagement.Domain.Entities;

public class MemberWorkoutAchievement
{
    public Guid Id { get; set; }
    public Guid MemberId { get; set; }
    public string AchievementCode { get; set; } = string.Empty;
    public DateOnly AwardedOnDate { get; set; }
    public DateTime AwardedAtUtc { get; set; }

    public Member Member { get; set; } = null!;
}
