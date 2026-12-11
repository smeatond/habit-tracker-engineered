using HabitTracker.Web;
using HabitTracker.Web.Browser;
using HabitTracker.Web.Services;
using HabitTracker.Web.Storage;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IHabitStore, LocalStorageHabitStore>();
builder.Services.AddSingleton<IAppFocusEvents, BrowserAppFocusEvents>();
builder.Services.AddSingleton<IFileDownload, BrowserFileDownload>();
builder.Services.AddSingleton<IModalDialog, BrowserModalDialog>();
builder.Services.AddSingleton<BackupDownloader>();
builder.Services.AddSingleton<DataExporter>();
builder.Services.AddSingleton<ImportFileReader>();
builder.Services.AddSingleton<HabitTrackerService>();

await builder.Build().RunAsync();
