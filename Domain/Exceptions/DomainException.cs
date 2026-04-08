namespace ArquicExagonal.Domain.Exceptions;

/// <summary>
/// Excepción base para reglas de negocio violadas en el dominio.
/// Resulta en un 400 Bad Request en la capa API.
/// </summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}
