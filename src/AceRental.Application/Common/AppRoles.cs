using AceRental.Domain.Common;

namespace AceRental.Application.Common
{
    public static class AppRoles
    {
        /// <summary>Rôle attribué par AuthServer à tout utilisateur inscrit sur l'application web (user:{clientId}).</summary>
        public const string Client = "user:webapp-ace-rental";

        /// <summary>Simple client : uniquement le rôle <see cref="Client"/>, sans rôle supplémentaire.</summary>
        public static bool IsClientOnly(this ICurrentUserService user)
        {
            var roles = user.Roles ?? [];
            return roles.Count > 0 && roles.All(role => role == Client);
        }
    }
}
