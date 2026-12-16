using ImageViewer.Cli;
using ImageViewer.Core.CommandLine;
using ImageViewer.Core.Imaging;

// Windows по умолчанию выводит в консоль не в UTF-8, и русский текст превращается в знаки вопроса.
Console.OutputEncoding = System.Text.Encoding.UTF8;

try
{
    return await Commands.RunAsync(args);
}
catch (CommandLineException exception)
{
    Console.Error.WriteLine(exception.Message);
    Console.Error.WriteLine("Справка: imgview-cli help");
    return 2;
}
catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
    or NotSupportedException or ArgumentException or ImageDecodeException)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}
