namespace AceRental.Application.Exceptions;

/// <summary>
/// Exception levée quand une règle métier est violée (→ 409 Conflict)
/// Ex : équipement non disponible pour les dates demandées
/// </summary>
public class SendMailException : Exception
{
    public SendMailException(string message) : base(message)
    {
    }
}
