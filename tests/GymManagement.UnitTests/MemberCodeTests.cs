using GymManagement.Domain.Members;

namespace GymManagement.UnitTests;

public class MemberCodeTests
{
    [Fact]
    public void Formats_code_with_year_and_padded_sequence()
    {
        Assert.Equal("GYM-2026-0001", MemberCode.Format(2026, 1));
        Assert.Equal("GYM-2026-0012", MemberCode.Format(2026, 12));
    }
}
