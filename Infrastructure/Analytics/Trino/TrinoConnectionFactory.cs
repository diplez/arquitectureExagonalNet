using Microsoft.Extensions.Options;
using Trino.Data.ADO.Server;

namespace ArquicExagonal.Infrastructure.Analytics.Trino;

/// <summary>
/// Crea conexiones ADO.NET hacia Trino. Verificado con Trino.Client.ADO 1.0.11:
/// las clases reales viven en el namespace Trino.Data.ADO.Server (no Trino.Client,
/// como sugiere el README del repo público del cliente).
/// </summary>
public class TrinoConnectionFactory
{
    private readonly TrinoOptions _options;

    public TrinoConnectionFactory(IOptions<TrinoOptions> options) => _options = options.Value;

    public TrinoConnection Create()
    {
        var properties = new TrinoConnectionProperties
        {
            Server = new Uri(_options.Server),
            Catalog = _options.Catalog,
            Schema = _options.Schema,
            User = _options.User,
        };

        return new TrinoConnection(properties);
    }
}
