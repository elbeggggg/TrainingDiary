using Microsoft.EntityFrameworkCore;
using TrainingDiary.Api.Models;

namespace TrainingDiary.Api.Data;

public sealed class TrainingDiaryDbContext(DbContextOptions<TrainingDiaryDbContext> options)
    : DbContext(options)
{
    public DbSet<DiaryUser> Users => Set<DiaryUser>();
    public DbSet<UserSession> Sessions => Set<UserSession>();
    public DbSet<Training> Trainings => Set<Training>();
    public DbSet<TrainingExercise> Exercises => Set<TrainingExercise>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserSession>(session =>
        {
            session.ToTable("Sessions", "dbo");
            session.Property(value => value.Id).ValueGeneratedNever();
            session.HasIndex(value => value.ExpiresAt);
            session.HasOne<DiaryUser>().WithMany().HasForeignKey(value => value.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DiaryUser>(user =>
        {
            user.ToTable("Users", "dbo", table =>
                table.HasCheckConstraint("CK_Users_LoginLength", "LEN([Login]) >= 4"));
            user.Property(value => value.Login).HasMaxLength(100).IsRequired();
            user.Property(value => value.PasswordHash).HasMaxLength(512).IsRequired();
            user.HasIndex(value => value.Login).IsUnique().HasDatabaseName("IX_Users_Login");
            user.HasMany(value => value.Trainings)
                .WithOne()
                .HasForeignKey(value => value.UserId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Training>(training =>
        {
            training.ToTable("Trainings", "dbo");
            training.HasIndex(value => new { value.UserId, value.Date })
                .IsDescending(false, true);
            training.HasMany(value => value.Exercises)
                .WithOne()
                .HasForeignKey(value => value.TrainingId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TrainingExercise>(exercise =>
        {
            exercise.ToTable("Exercises", "dbo", table =>
            {
                table.HasCheckConstraint("CK_Exercises_Name", "LEN(LTRIM([Name])) > 0");
                table.HasCheckConstraint("CK_Exercises_Sets", "[Sets] > 0");
                table.HasCheckConstraint("CK_Exercises_Repetitions", "[Repetitions] > 0");
                table.HasCheckConstraint("CK_Exercises_WeightKg", "[WeightKg] > 0");
            });
            exercise.Property(value => value.Name).HasMaxLength(150).IsRequired();
            exercise.Property(value => value.WeightKg).HasPrecision(9, 2);
        });
    }
}
