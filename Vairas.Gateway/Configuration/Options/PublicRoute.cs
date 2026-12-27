namespace Vairas.Gateway.Configuration.Options;

public sealed record PublicRoute(
    string Id,
    string Service,
    string Method,
    string Path,
    bool Anonymous = false,
    bool FileTransfer = false,
    bool Upload = false
);
