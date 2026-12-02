using System;
using System.IO;
namespace PpgCs.Tool
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            var cli = new Cli(PatchProfile.PeoplePlayground_1_28_61(), Path.Combine(AppContext.BaseDirectory, Patcher.LoaderFile), Console.In, Console.Out, Console.Error);
            return cli.Run(args);
        }
    }
}
