using GymManagement.Domain.Entities;
using GymManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace GymManagement.Infrastructure.Persistence;

public class GymDbContext : IdentityDbContext<ApplicationUser>
{
    public GymDbContext(DbContextOptions<GymDbContext> options)
        : base(options)
    {
    }

    public DbSet<Member> Members => Set<Member>();
    public DbSet<MemberDevice> MemberDevices => Set<MemberDevice>();
    public DbSet<MemberCodeSequence> MemberCodeSequences => Set<MemberCodeSequence>();
    public DbSet<MembershipPlan> MembershipPlans => Set<MembershipPlan>();
    public DbSet<MemberSubscription> MemberSubscriptions => Set<MemberSubscription>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentRefund> PaymentRefunds => Set<PaymentRefund>();
    public DbSet<PaymentReversal> PaymentReversals => Set<PaymentReversal>();
    public DbSet<PaymentReceiptSequence> PaymentReceiptSequences => Set<PaymentReceiptSequence>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<MemberQrCredential> MemberQrCredentials => Set<MemberQrCredential>();
    public DbSet<AttendanceKiosk> AttendanceKiosks => Set<AttendanceKiosk>();
    public DbSet<AttendanceKioskEvent> AttendanceKioskEvents => Set<AttendanceKioskEvent>();
    public DbSet<GymSettings> GymSettings => Set<GymSettings>();
    public DbSet<MonthlyAttendanceGoal> MonthlyAttendanceGoals => Set<MonthlyAttendanceGoal>();
    public DbSet<MemberAchievement> MemberAchievements => Set<MemberAchievement>();
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<WorkoutPlan> WorkoutPlans => Set<WorkoutPlan>();
    public DbSet<WorkoutPlanVersion> WorkoutPlanVersions => Set<WorkoutPlanVersion>();
    public DbSet<WorkoutDay> WorkoutDays => Set<WorkoutDay>();
    public DbSet<WorkoutDayExercise> WorkoutDayExercises => Set<WorkoutDayExercise>();
    public DbSet<MemberWorkoutAssignment> MemberWorkoutAssignments => Set<MemberWorkoutAssignment>();
    public DbSet<WorkoutSession> WorkoutSessions => Set<WorkoutSession>();
    public DbSet<WorkoutSessionExercise> WorkoutSessionExercises => Set<WorkoutSessionExercise>();
    public DbSet<WorkoutSetLog> WorkoutSetLogs => Set<WorkoutSetLog>();
    public DbSet<MemberWeeklyWorkoutGoal> MemberWeeklyWorkoutGoals => Set<MemberWeeklyWorkoutGoal>();
    public DbSet<MemberWorkoutAchievement> MemberWorkoutAchievements => Set<MemberWorkoutAchievement>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Member>(entity =>
        {
            entity.ToTable("Members");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.MemberCode).HasMaxLength(20).IsRequired();
            entity.Property(x => x.UserId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.MobileNumber).HasMaxLength(15).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(256);
            entity.Property(x => x.Address).HasMaxLength(400);
            entity.Property(x => x.EmergencyContactName).HasMaxLength(150);
            entity.Property(x => x.EmergencyContactPhone).HasMaxLength(15);
            entity.Property(x => x.PhotoPath).HasMaxLength(260);
            entity.Property(x => x.PinHash).HasMaxLength(500).IsRequired();
            entity.HasIndex(x => x.MemberCode).IsUnique();
            entity.HasIndex(x => x.MobileNumber).IsUnique();
            entity.HasIndex(x => x.UserId).IsUnique();
            entity.HasIndex(x => x.FullName);
            entity.HasIndex(x => x.AccountStatus);
            entity.HasMany(x => x.Devices)
                .WithOne(x => x.Member)
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.Subscriptions)
                .WithOne(x => x.Member)
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(x => x.AttendanceRecords)
                .WithOne(x => x.Member)
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(x => x.Achievements)
                .WithOne(x => x.Member)
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(x => x.WorkoutAssignments)
                .WithOne(x => x.Member)
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(x => x.WorkoutSessions)
                .WithOne(x => x.Member)
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(x => x.WeeklyWorkoutGoals)
                .WithOne(x => x.Member)
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(x => x.WorkoutAchievements)
                .WithOne(x => x.Member)
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<MemberDevice>(entity =>
        {
            entity.ToTable("MemberDevices");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.DeviceName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.DeviceTokenHash).HasMaxLength(500).IsRequired();
            entity.HasIndex(x => x.DeviceTokenHash).IsUnique();
            entity.HasIndex(x => x.MemberId);
            entity.Ignore(x => x.IsRevoked);
        });

        builder.Entity<MemberCodeSequence>(entity =>
        {
            entity.ToTable("MemberCodeSequences");
            entity.HasKey(x => x.Year);
            entity.Property(x => x.Year).ValueGeneratedNever();
        });

        builder.Entity<MembershipPlan>(entity =>
        {
            entity.ToTable("MembershipPlans");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(400);
            entity.Property(x => x.Price).HasPrecision(18, 2);
            entity.HasIndex(x => x.Name).IsUnique();
            entity.HasIndex(x => x.Status);
        });

        builder.Entity<MemberSubscription>(entity =>
        {
            entity.ToTable("MemberSubscriptions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PlanName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.AgreedPrice).HasPrecision(18, 2);
            entity.HasIndex(x => x.MemberId);
            entity.HasIndex(x => x.MembershipPlanId);
            entity.HasIndex(x => x.Status);
            entity.HasIndex(x => x.StartDate);
            entity.HasIndex(x => x.EndDate);
            entity.HasIndex(x => new { x.MemberId, x.StartDate, x.EndDate });
            entity.HasIndex(x => x.PreviousSubscriptionId)
                .IsUnique()
                .HasFilter("[PreviousSubscriptionId] IS NOT NULL");
            entity.HasOne(x => x.MembershipPlan)
                .WithMany(x => x.Subscriptions)
                .HasForeignKey(x => x.MembershipPlanId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.PreviousSubscription)
                .WithOne(x => x.NextSubscription)
                .HasForeignKey<MemberSubscription>(x => x.PreviousSubscriptionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(x => x.Payments)
                .WithOne(x => x.Subscription)
                .HasForeignKey(x => x.SubscriptionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Payment>(entity =>
        {
            entity.ToTable("Payments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ReceiptNumber).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.TransactionReference).HasMaxLength(80);
            entity.Property(x => x.Notes).HasMaxLength(400);
            entity.Property(x => x.RecordedByUserId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.RecordedByUserName).HasMaxLength(256).IsRequired();
            entity.Property(x => x.IdempotencyKey).HasMaxLength(80).IsRequired();
            entity.HasIndex(x => x.ReceiptNumber).IsUnique();
            entity.HasIndex(x => x.IdempotencyKey).IsUnique();
            entity.HasIndex(x => x.MemberId);
            entity.HasIndex(x => x.SubscriptionId);
            entity.HasIndex(x => x.PaidAtUtc);
            entity.HasIndex(x => x.Method);
            entity.HasOne(x => x.Member)
                .WithMany()
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Reversal)
                .WithOne(x => x.Payment)
                .HasForeignKey<PaymentReversal>(x => x.PaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(x => x.Refunds)
                .WithOne(x => x.Payment)
                .HasForeignKey(x => x.PaymentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<PaymentRefund>(entity =>
        {
            entity.ToTable("PaymentRefunds");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Reason).HasMaxLength(400).IsRequired();
            entity.Property(x => x.RecordedByUserId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.RecordedByUserName).HasMaxLength(256).IsRequired();
            entity.HasIndex(x => x.PaymentId);
            entity.HasIndex(x => x.RefundedAtUtc);
        });

        builder.Entity<PaymentReversal>(entity =>
        {
            entity.ToTable("PaymentReversals");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Reason).HasMaxLength(400).IsRequired();
            entity.Property(x => x.ReversedByUserId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.ReversedByUserName).HasMaxLength(256).IsRequired();
            entity.HasIndex(x => x.PaymentId).IsUnique();
        });

        builder.Entity<PaymentReceiptSequence>(entity =>
        {
            entity.ToTable("PaymentReceiptSequences");
            entity.HasKey(x => x.Year);
            entity.Property(x => x.Year).ValueGeneratedNever();
        });

        builder.Entity<AttendanceRecord>(entity =>
        {
            entity.ToTable("AttendanceRecords");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.CorrectedByUserId).HasMaxLength(450);
            entity.Property(x => x.CorrectedByUserName).HasMaxLength(256);
            entity.Property(x => x.CorrectionReason).HasMaxLength(400);
            entity.HasIndex(x => new { x.MemberId, x.AttendanceDate }).IsUnique();
            entity.HasIndex(x => x.AttendanceDate);
            entity.HasIndex(x => x.MemberId);
            entity.HasIndex(x => x.CheckInAtUtc);
            entity.HasOne(x => x.MemberDevice)
                .WithMany()
                .HasForeignKey(x => x.MemberDeviceId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Kiosk)
                .WithMany()
                .HasForeignKey(x => x.KioskId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<MemberQrCredential>(entity =>
        {
            entity.ToTable("MemberQrCredentials");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasIndex(x => x.MemberId)
                .IsUnique()
                .HasFilter("[RevokedAtUtc] IS NULL")
                .HasDatabaseName("IX_MemberQrCredentials_ActiveMember");
            entity.HasOne(x => x.Member)
                .WithMany()
                .HasForeignKey(x => x.MemberId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AttendanceKiosk>(entity =>
        {
            entity.ToTable("AttendanceKiosks");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
            entity.Property(x => x.ActivationCodeHash).HasMaxLength(64).IsConcurrencyToken();
            entity.Property(x => x.SessionTokenHash).HasMaxLength(64);
            entity.HasIndex(x => x.ActivationCodeHash).IsUnique();
            entity.HasMany(x => x.Events)
                .WithOne(x => x.Kiosk)
                .HasForeignKey(x => x.KioskId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AttendanceKioskEvent>(entity =>
        {
            entity.ToTable("AttendanceKioskEvents");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ActorUserId).HasMaxLength(450);
            entity.Property(x => x.ActorUserName).HasMaxLength(256);
            entity.HasIndex(x => new { x.KioskId, x.OccurredAtUtc });
        });

        builder.Entity<GymSettings>(entity =>
        {
            entity.ToTable("GymSettings");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedNever();
            entity.Property(x => x.GymName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.AttendanceUrl).HasMaxLength(300).IsRequired();
            entity.Property(x => x.MonthlyAttendanceGoalDays).HasDefaultValue(12);
        });

        builder.Entity<MonthlyAttendanceGoal>(entity =>
        {
            entity.ToTable("MonthlyAttendanceGoals");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.Year, x.Month }).IsUnique();
        });

        builder.Entity<MemberAchievement>(entity =>
        {
            entity.ToTable("MemberAchievements");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AchievementCode).HasMaxLength(40).IsRequired();
            entity.HasIndex(x => new { x.MemberId, x.AchievementCode }).IsUnique();
            entity.HasIndex(x => x.AwardedAtUtc);
            entity.HasIndex(x => x.AwardedOnDate);
        });

        builder.Entity<Exercise>(entity =>
        {
            entity.ToTable("Exercises");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(500).IsRequired();
            entity.Property(x => x.SecondaryMuscleGroups).HasMaxLength(200);
            entity.Property(x => x.Instructions).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.BreathingGuidance).HasMaxLength(500);
            entity.Property(x => x.SafetyNotes).HasMaxLength(1000);
            entity.Property(x => x.ImageUrl).HasMaxLength(500);
            entity.Property(x => x.VideoUrl).HasMaxLength(500);
            entity.HasIndex(x => x.Name).IsUnique();
            entity.HasIndex(x => x.PrimaryMuscleGroup);
            entity.HasIndex(x => x.Category);
            entity.HasIndex(x => x.Difficulty);
            entity.HasIndex(x => x.IsActive);
        });

        builder.Entity<WorkoutPlan>(entity =>
        {
            entity.ToTable("WorkoutPlans");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.HasIndex(x => x.Name).IsUnique();
            entity.HasIndex(x => x.Status);
            entity.HasMany(x => x.Versions)
                .WithOne(x => x.WorkoutPlan)
                .HasForeignKey(x => x.WorkoutPlanId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(x => x.Assignments)
                .WithOne(x => x.WorkoutPlan)
                .HasForeignKey(x => x.WorkoutPlanId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<WorkoutPlanVersion>(entity =>
        {
            entity.ToTable("WorkoutPlanVersions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(500);
            entity.HasIndex(x => new { x.WorkoutPlanId, x.VersionNumber }).IsUnique();
            entity.HasIndex(x => x.Status);
            entity.HasMany(x => x.Days)
                .WithOne(x => x.WorkoutPlanVersion)
                .HasForeignKey(x => x.WorkoutPlanVersionId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.Assignments)
                .WithOne(x => x.WorkoutPlanVersion)
                .HasForeignKey(x => x.WorkoutPlanVersionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<WorkoutDay>(entity =>
        {
            entity.ToTable("WorkoutDays");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(400);
            entity.HasIndex(x => new { x.WorkoutPlanVersionId, x.DayNumber }).IsUnique();
            entity.HasMany(x => x.Exercises)
                .WithOne(x => x.WorkoutDay)
                .HasForeignKey(x => x.WorkoutDayId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<WorkoutDayExercise>(entity =>
        {
            entity.ToTable("WorkoutDayExercises");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.WeightGuidance).HasMaxLength(120);
            entity.Property(x => x.Instructions).HasMaxLength(500);
            entity.HasIndex(x => new { x.WorkoutDayId, x.DisplayOrder }).IsUnique();
            entity.HasIndex(x => x.ExerciseId);
            entity.HasOne(x => x.Exercise)
                .WithMany(x => x.WorkoutDayExercises)
                .HasForeignKey(x => x.ExerciseId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<MemberWorkoutAssignment>(entity =>
        {
            entity.ToTable("MemberWorkoutAssignments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Notes).HasMaxLength(400);
            entity.HasIndex(x => new { x.MemberId, x.CreatedAtUtc })
                .HasDatabaseName("IX_MemberWorkoutAssignments_MemberHistory");
            entity.HasIndex(x => x.WorkoutPlanId);
            entity.HasIndex(x => x.WorkoutPlanVersionId);
            entity.HasIndex(x => x.Status);
            entity.HasIndex(x => x.MemberId)
                .IsUnique()
                .HasFilter("[Status] = 1")
                .HasDatabaseName("IX_MemberWorkoutAssignments_ActiveMember");
        });

        builder.Entity<WorkoutSession>(entity =>
        {
            entity.ToTable("WorkoutSessions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PlanName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.WorkoutTitle).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Notes).HasMaxLength(400);
            entity.Property(x => x.StartRequestId).HasMaxLength(80);
            entity.Property(x => x.RowVersion).IsRowVersion();
            entity.HasIndex(x => new { x.MemberId, x.WorkoutDate, x.StartedAtUtc })
                .HasDatabaseName("IX_WorkoutSessions_MemberDate");
            entity.HasIndex(x => x.MemberWorkoutAssignmentId);
            entity.HasIndex(x => x.WorkoutPlanVersionId);
            entity.HasIndex(x => x.WorkoutDayId);
            entity.HasIndex(x => x.Status);
            entity.HasIndex(x => x.MemberId)
                .IsUnique()
                .HasFilter("[Status] = 1")
                .HasDatabaseName("IX_WorkoutSessions_ActiveMember");
            entity.HasIndex(x => new { x.MemberId, x.WorkoutDate })
                .IsUnique()
                .HasFilter("[Status] = 2")
                .HasDatabaseName("IX_WorkoutSessions_CompletedMemberDate");
            entity.HasIndex(x => new { x.MemberId, x.StartRequestId })
                .IsUnique()
                .HasFilter("[StartRequestId] IS NOT NULL")
                .HasDatabaseName("IX_WorkoutSessions_MemberStartRequest");
            entity.HasOne(x => x.Assignment)
                .WithMany()
                .HasForeignKey(x => x.MemberWorkoutAssignmentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.WorkoutPlanVersion)
                .WithMany()
                .HasForeignKey(x => x.WorkoutPlanVersionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.WorkoutDay)
                .WithMany()
                .HasForeignKey(x => x.WorkoutDayId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(x => x.Exercises)
                .WithOne(x => x.WorkoutSession)
                .HasForeignKey(x => x.WorkoutSessionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<WorkoutSessionExercise>(entity =>
        {
            entity.ToTable("WorkoutSessionExercises");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ExerciseName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Instructions).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.ExerciseInstructions).HasMaxLength(500);
            entity.Property(x => x.SafetyNotes).HasMaxLength(1000);
            entity.Property(x => x.ImageUrl).HasMaxLength(500);
            entity.Property(x => x.VideoUrl).HasMaxLength(500);
            entity.Property(x => x.WeightGuidance).HasMaxLength(120);
            entity.Property(x => x.SkipReason).HasMaxLength(200);
            entity.HasIndex(x => new { x.WorkoutSessionId, x.WorkoutDayExerciseId }).IsUnique();
            entity.HasIndex(x => new { x.WorkoutSessionId, x.DisplayOrder }).IsUnique();
            entity.HasIndex(x => x.ExerciseId);
            entity.HasOne(x => x.WorkoutDayExercise)
                .WithMany()
                .HasForeignKey(x => x.WorkoutDayExerciseId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Exercise)
                .WithMany()
                .HasForeignKey(x => x.ExerciseId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(x => x.Sets)
                .WithOne(x => x.WorkoutSessionExercise)
                .HasForeignKey(x => x.WorkoutSessionExerciseId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<WorkoutSetLog>(entity =>
        {
            entity.ToTable("WorkoutSetLogs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.WeightKg).HasPrecision(6, 2);
            entity.Property(x => x.Notes).HasMaxLength(400);
            entity.HasIndex(x => new { x.WorkoutSessionExerciseId, x.SetNumber }).IsUnique();
            entity.HasIndex(x => x.WorkoutSessionExerciseId);
        });

        builder.Entity<MemberWeeklyWorkoutGoal>(entity =>
        {
            entity.ToTable("MemberWeeklyWorkoutGoals");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.MemberId, x.WeekStartDate }).IsUnique();
            entity.HasIndex(x => x.WeekStartDate);
        });

        builder.Entity<MemberWorkoutAchievement>(entity =>
        {
            entity.ToTable("MemberWorkoutAchievements");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AchievementCode).HasMaxLength(40).IsRequired();
            entity.HasIndex(x => new { x.MemberId, x.AchievementCode }).IsUnique();
            entity.HasIndex(x => x.AwardedAtUtc);
            entity.HasIndex(x => x.AwardedOnDate);
        });
    }
}
