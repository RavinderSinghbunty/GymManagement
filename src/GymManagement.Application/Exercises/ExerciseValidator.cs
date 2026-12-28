using GymManagement.Application.Common;
using GymManagement.Domain.Enums;

namespace GymManagement.Application.Exercises;

public static class ExerciseValidator
{
    public static void Validate(ExerciseUpsertRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length is < 2 or > 120)
        {
            errors["name"] = ["Exercise name must be between 2 and 120 characters."];
        }

        if (string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length > 500)
        {
            errors["description"] = ["Description is required and cannot exceed 500 characters."];
        }

        if (!Enum.IsDefined(request.PrimaryMuscleGroup))
        {
            errors["primaryMuscleGroup"] = ["Primary muscle group is invalid."];
        }

        if (request.SecondaryMuscleGroups.Any(x => !Enum.IsDefined(x) || x == request.PrimaryMuscleGroup))
        {
            errors["secondaryMuscleGroups"] = ["Secondary muscle groups must be valid and different from the primary group."];
        }

        if (!Enum.IsDefined(request.Category))
        {
            errors["category"] = ["Exercise category is invalid."];
        }

        if (!Enum.IsDefined(request.Equipment))
        {
            errors["equipment"] = ["Equipment is invalid."];
        }

        if (!Enum.IsDefined(request.Difficulty))
        {
            errors["difficulty"] = ["Difficulty is invalid."];
        }

        if (string.IsNullOrWhiteSpace(request.Instructions) || request.Instructions.Trim().Length > 2000)
        {
            errors["instructions"] = ["Instructions are required and cannot exceed 2000 characters."];
        }

        if (!string.IsNullOrWhiteSpace(request.BreathingGuidance) && request.BreathingGuidance.Trim().Length > 500)
        {
            errors["breathingGuidance"] = ["Breathing guidance cannot exceed 500 characters."];
        }

        if (!string.IsNullOrWhiteSpace(request.SafetyNotes) && request.SafetyNotes.Trim().Length > 1000)
        {
            errors["safetyNotes"] = ["Safety notes cannot exceed 1000 characters."];
        }

        ValidateUrl(request.ImageUrl, "imageUrl", errors);
        ValidateUrl(request.VideoUrl, "videoUrl", errors);

        if (errors.Count > 0)
        {
            throw new AppValidationException("The exercise details are invalid.", errors);
        }
    }

    public static void ValidateQuery(ExerciseListQuery query)
    {
        var errors = new Dictionary<string, string[]>();
        if (query.Page < 1)
        {
            errors["page"] = ["Page must be 1 or greater."];
        }

        if (query.PageSize is < 1 or > 100)
        {
            errors["pageSize"] = ["Page size must be between 1 and 100."];
        }

        if (query.MuscleGroup.HasValue && !Enum.IsDefined(query.MuscleGroup.Value))
        {
            errors["muscleGroup"] = ["Muscle group is invalid."];
        }

        if (query.Category.HasValue && !Enum.IsDefined(query.Category.Value))
        {
            errors["category"] = ["Exercise category is invalid."];
        }

        if (query.Difficulty.HasValue && !Enum.IsDefined(query.Difficulty.Value))
        {
            errors["difficulty"] = ["Difficulty is invalid."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The exercise list query is invalid.", errors);
        }
    }

    private static void ValidateUrl(string? value, string field, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (value.Trim().Length > 500 ||
            !Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            errors[field] = ["Enter a valid http or https URL."];
        }
    }
}
