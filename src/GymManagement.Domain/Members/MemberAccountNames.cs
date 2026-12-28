namespace GymManagement.Domain.Members;

public static class MemberAccountNames
{
    public static string ForMember(Guid memberId) => $"member-{memberId:N}";
}
