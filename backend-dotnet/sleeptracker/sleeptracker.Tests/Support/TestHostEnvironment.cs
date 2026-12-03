using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace sleeptracker.Tests.Support;

internal sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
{
    public static TestHostEnvironment Development => new(Environments.Development);
    public static TestHostEnvironment Production => new(Environments.Production);
    public string EnvironmentName { get; set; } = environmentName;
    public string ApplicationName { get; set; } = "sleeptracker";
    public string ContentRootPath { get; set; } = Path.GetTempPath();
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
