using System.Text;
using MyLibrary.App;
using MyLibrary.Shell;
namespace MyLibrary;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args is ["--search-api"])
        {
            Console.InputEncoding = new UTF8Encoding(false);
            Console.OutputEncoding = new UTF8Encoding(false);
            Environment.ExitCode = SearchApi.Run(Console.In,Console.Out,Console.Error);
            return;
        }
        var application=new DesktopApplication {Arguments=args};
        Environment.ExitCode=application.Run();
    }
}
