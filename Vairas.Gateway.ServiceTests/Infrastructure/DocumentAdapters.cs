namespace Vairas.Gateway.ServiceTests.Infrastructure;

/// <summary>
/// The three adapters of Document Management this test replaces: files are kept in memory, every file is clean, and
/// a document is filled by the real template engine while its PDF is a fixed sequence of bytes.
/// </summary>
public static class DocumentAdapters
{
    public static readonly byte[] Pdf = "%PDF-1.7 Synthetic Gateway contract transport fixture"u8.ToArray();

    public static IFileStorage Storage()
    {
        var files = new Dictionary<string, byte[]>();
        var storage = new Mock<IFileStorage>(MockBehavior.Strict);
        storage
            .Setup(x =>
                x.PutAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .Returns(
                (string key, byte[] bytes, string _, CancellationToken _) =>
                {
                    files.Add(key, bytes);
                    return Task.CompletedTask;
                }
            );
        storage
            .Setup(x => x.GetAsync(It.IsAny<string>(), It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .Returns((string key, long _, CancellationToken _) => Task.FromResult(files[key]));
        return storage.Object;
    }

    public static IFileScanner Scanner()
    {
        var scanner = new Mock<IFileScanner>(MockBehavior.Strict);
        scanner
            .Setup(x => x.ScanAsync(It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ScanStatus.Clean);
        return scanner.Object;
    }

    public static IDocumentRenderer Renderer()
    {
        var engine = new DocxRenderer(new(), new());
        var renderer = new Mock<IDocumentRenderer>(MockBehavior.Strict);
        renderer
            .Setup(x => x.ValidateTemplate(It.IsAny<byte[]>(), It.IsAny<DocumentKind?>()))
            .Callback((byte[] bytes, DocumentKind? kind) => engine.ValidateTemplate(bytes, kind));
        renderer
            .Setup(x => x.RenderAsync(It.IsAny<byte[]>(), It.IsAny<RenderBasis>(), It.IsAny<CancellationToken>()))
            .Returns(
                (byte[] bytes, RenderBasis basis, CancellationToken _) =>
                    Task.FromResult(new RenderOutput(engine.Fill(bytes, basis), Pdf, "gateway-smoke-fixture"))
            );
        return renderer.Object;
    }
}
