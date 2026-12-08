namespace AceRental.Domain.Common
{
    public interface ICurrentUserService
    {
        string? UserId { get; }
        string? UserName { get; }
        string? Email { get; }
        /// <summary>Rôles du jeton (claim "role").</summary>
        IReadOnlyCollection<string> Roles { get; }
        bool IsAuthenticated { get; }
    }
}