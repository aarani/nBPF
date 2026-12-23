// Serves a folder on localhost, as a static host would, for trying a site before it is published.
//
//   dotnet run eng/serve-static.cs -- "$PWD/<folder>" [port]     an absolute path: a web file-based app runs from the folder of its source
#:sdk Microsoft.NET.Sdk.Web
#:property PublishAot=false
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder();
builder.Logging.ClearProviders();
var app = builder.Build();
var files = new PhysicalFileProvider(Path.GetFullPath(args[0]));
app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
app.UseStaticFiles(new StaticFileOptions { FileProvider = files, ServeUnknownFileTypes = true });
app.Run($"http://localhost:{(args.Length > 1 ? args[1] : "3000")}");
