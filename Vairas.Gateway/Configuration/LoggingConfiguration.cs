namespace Vairas.Gateway.Configuration;

public static class LoggingConfiguration
{
    public static ILoggingBuilder AddJsonLogging(this ILoggingBuilder logging)
    {
        logging.ClearProviders();
        logging.AddJsonConsole(options => options.IncludeScopes = true);
        return logging;
    }
}
