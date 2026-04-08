namespace ArquicExagonal.Domain.Exceptions;

/// <summary>
/// Se lanza cuando un recurso solicitado no existe.
/// Resulta en un 404 Not Found en la capa API.
/// </summary>
public class NotFoundException : Exception
{
    public NotFoundException(string name, object key)
        : base($"Entity '{name}' with key '{key}' was not found.") { }
}
