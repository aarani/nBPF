// Drives the playground in VS Code for the Web with a headless Chromium: the extension eng/build-playground.sh made, on the samples it serves.
//
//   dotnet run eng/playground-browser-test.cs -- install                         downloads Chromium (and, on CI, its system libraries)
//   dotnet run eng/playground-browser-test.cs -- <url of the workbench> <dir>   runs the checks, leaving screenshots in <dir>
//
// The URL has {0} where the sample's name goes.
#:package Microsoft.Playwright@1.55.0
#:property PublishAot=false
using Microsoft.Playwright;

if (args is ["install"])
    return Microsoft.Playwright.Program.Main(["install", "--with-deps", "chromium"]);

var (url, screenshots) = (args[0], args[1]);
Directory.CreateDirectory(screenshots);
using var playwright = await Playwright.CreateAsync();
await using var browser = await playwright.Chromium.LaunchAsync();
var failed = 0;

await Sample("Counter", async page =>
{
    await Open(page, "Kernel", "Counter.cs");
    // The sample as it opens is a program that builds.
    await page.Keyboard.PressAsync("Control+Shift+M");
    await page.GetByText("No problems have been detected").First.WaitForAsync();
    await page.Keyboard.PressAsync("Control+Shift+M");
    await TypeBefore(page, "return 0;", "byUser.");
    await Offered(page, "Lookup");
    await page.Keyboard.PressAsync("Escape");
    await Undo(page);

    await Open(page, "Host", "Program.cs");
    await TypeBefore(page, "using var stop", "counter.");
    await Offered(page, "ByUser");
});

await Sample("UnboundedLoop", async page =>
{
    await Open(page, "Kernel", "UnboundedLoop.cs");
    await page.Keyboard.PressAsync("Control+Shift+M");
    // In the Problems panel, not anywhere on the page: the sample's own line says "// error NBPF6001" in the editor.
    await page.Locator(".markers-panel").GetByText("NBPF6001").First.WaitForAsync();
});

return failed == 0 ? 0 : 1;

async Task Sample(string name, Func<IPage, Task> checks)
{
    var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 1400, Height = 850 } });
    page.SetDefaultTimeout(180_000);
    page.Console += (_, m) => { if (m.Type == "error" && m.Text.Contains("nbpf", StringComparison.OrdinalIgnoreCase)) Console.WriteLine("console: " + m.Text); };
    var clock = System.Diagnostics.Stopwatch.StartNew();
    try
    {
        await page.GotoAsync(string.Format(url, name));
        await page.WaitForSelectorAsync(".monaco-workbench");
        // A browser that has not been here is first told what the page is; the service loads behind the dialog.
        var about = page.Locator(".monaco-dialog-box");
        await about.GetByText("the usual C# compiler (Roslyn)").WaitForAsync();
        await about.GetByRole(AriaRole.Button, new() { Name = "OK" }).ClickAsync();
        await about.WaitForAsync(new() { State = WaitForSelectorState.Hidden });
        await page.GetByText("nBPF ready").First.WaitForAsync();
        Console.WriteLine($"{name}: ready after {clock.ElapsedMilliseconds} ms");
        await checks(page);
        Console.WriteLine($"{name}: passed");
    }
    catch (Exception e)
    {
        failed++;
        Console.WriteLine($"{name}: FAILED: {e.Message.Split('\n')[0]}");
    }

    await page.ScreenshotAsync(new() { Path = Path.Combine(screenshots, name + ".png") });
    await page.CloseAsync();
}

static async Task Open(IPage page, string folder, string file)
{
    // The tree may still be revealing the file the page opened with: ask the folder whether it is open, rather than click it on the chance that it is not.
    await page.WaitForTimeoutAsync(1000);
    var parent = page.GetByRole(AriaRole.Treeitem, new() { Name = folder, Exact = true });
    if (await parent.GetAttributeAsync("aria-expanded") == "false")
        await parent.ClickAsync();
    await page.GetByRole(AriaRole.Treeitem, new() { Name = file, Exact = true }).DblClickAsync();
    await page.Locator(".view-line").First.WaitForAsync();
}

static async Task TypeBefore(IPage page, string line, string text)
{
    await page.Locator(".view-line", new() { HasText = line }).First.ClickAsync();
    await page.Keyboard.PressAsync("Home");
    await page.Keyboard.PressAsync("Enter");
    await page.Keyboard.PressAsync("ArrowUp");
    await page.Keyboard.TypeAsync(text, new() { Delay = 50 });
}

static Task Offered(IPage page, string name) => page.Locator(".suggest-widget .monaco-list-row .label-name", new() { HasTextString = name }).First.WaitForAsync();

static async Task Undo(IPage page)
{
    for (var i = 0; i < 12; i++)
        await page.Keyboard.PressAsync("Control+z");
}
