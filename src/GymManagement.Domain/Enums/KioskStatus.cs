namespace GymManagement.Domain.Enums;

public enum KioskStatus
{
    AwaitingActivation = 1,
    Active = 2,

    /// <summary>The activation code or the session ran out. A new activation code is needed.</summary>
    Expired = 3,
    Revoked = 4
}
