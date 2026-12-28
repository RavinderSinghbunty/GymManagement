using GymManagement.Application.Common;
using GymManagement.Application.Exercises;
using GymManagement.Domain.Enums;

namespace GymManagement.UnitTests;

public class ExerciseValidatorTests
{
    [Fact]
    public void Accepts_valid_exercise()
    {
        ExerciseValidator.Validate(ValidExercise());
    }

    [Fact]
    public void Rejects_missing_required_fields_and_invalid_urls()
    {
        var request = ValidExercise();
        request.Name = "A";
        request.Description = "";
        request.Instructions = "";
        request.ImageUrl = "javascript:alert(1)";
        request.VideoUrl = "ftp://example.com/video";

        var exception = Assert.Throws<AppValidationException>(() => ExerciseValidator.Validate(request));
        Assert.True(exception.Errors.ContainsKey("name"));
        Assert.True(exception.Errors.ContainsKey("description"));
        Assert.True(exception.Errors.ContainsKey("instructions"));
        Assert.True(exception.Errors.ContainsKey("imageUrl"));
        Assert.True(exception.Errors.ContainsKey("videoUrl"));
    }

    [Fact]
    public void Rejects_secondary_muscle_matching_primary()
    {
        var request = ValidExercise();
        request.SecondaryMuscleGroups = [MuscleGroup.Chest];

        var exception = Assert.Throws<AppValidationException>(() => ExerciseValidator.Validate(request));
        Assert.True(exception.Errors.ContainsKey("secondaryMuscleGroups"));
    }

    private static ExerciseUpsertRequest ValidExercise() => new()
    {
        Name = "Barbell Bench Press",
        Description = "A chest press performed lying on a bench.",
        PrimaryMuscleGroup = MuscleGroup.Chest,
        SecondaryMuscleGroups = [MuscleGroup.Triceps],
        Category = ExerciseCategory.Strength,
        Equipment = EquipmentType.Barbell,
        Difficulty = DifficultyLevel.Beginner,
        Instructions = "Lie on the bench, lower the bar to the chest and press up with control.",
        ImageUrl = "https://example.com/bench.png",
        VideoUrl = "https://example.com/bench.mp4"
    };
}
