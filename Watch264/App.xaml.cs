using System.IO;
using System.Windows;
using Watch264.Application.Playback;
using Watch264.Domain.Parsing;
using Watch264.Infrastructure.Decoding;
using Watch264.Infrastructure.Export;
using Watch264.Infrastructure.Indexing;
using Watch264.Presentation.Services;

namespace Watch264;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var spsParser = new H264SpsParser();
        var streamIndexer = new H264AnnexBIndexer(spsParser);
        var decoderFactory = new H264DecoderSessionFactory();
        var controller = new MediaPlayerController(streamIndexer, decoderFactory);
        var mp4Exporter = new Mp4Exporter();
        var fileDialogService = new WpfFileDialogService();
        var snapshotService = new PngSnapshotService();
        var externalLauncher = new ShellExternalLauncher();

        var mainWindow = new MainWindow(controller, mp4Exporter, fileDialogService, snapshotService, externalLauncher);
        mainWindow.Show();

        if (e.Args.Length > 0 && File.Exists(e.Args[0]))
        {
            _ = mainWindow.OpenFileAsync(e.Args[0]);
        }
    }
}
