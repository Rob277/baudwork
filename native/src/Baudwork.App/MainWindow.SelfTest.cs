using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Baudwork.App.Services;
using Baudwork.App.Views;

namespace Baudwork.App;

/// <summary>
/// A diagnostic run that exercises the real UI tree from inside the process:
/// it raises genuine Click events and measures how long the UI thread takes to
/// settle. It exists to answer "is it slow or is it dead?" without a mouse.
/// </summary>
public sealed partial class MainWindow
{
    internal async Task RunSelfTestAsync()
    {
        void Line(string text) => Program.AppendSelfTest(text);

        try
        {
            Line($"pages={_pages.Count} navButtons={_navButtons.Count}");

            foreach (Page page in Enum.GetValues<Page>())
            {
                var sw = Stopwatch.StartNew();
                _vm.Go(page);
                sw.Stop();
                var ok = ReferenceEquals(_content.Content, _pages[page]);
                Line($"goto {page}: {sw.Elapsed.TotalMilliseconds:0.0} ms ok={ok}");
            }

            foreach (var (navPage, anchor, button) in _navButtons)
            {
                var sw = Stopwatch.StartNew();
                try
                {
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
                    sw.Stop();
                    var ok = ReferenceEquals(_content.Content, _pages[navPage]);
                    Line($"click {navPage}/{anchor ?? "-"}: {sw.Elapsed.TotalMilliseconds:0.0} ms ok={ok}");
                }
                catch (Exception ex)
                {
                    Line($"click {navPage}/{anchor ?? "-"}: THREW {ex.GetType().Name}: {ex.Message}");
                }
            }

            _vm.Go(Page.Operate);
            foreach (var id in new[] { "psk31", "rtty75", "ft8" })
            {
                try
                {
                    var vmOnly = Stopwatch.StartNew();
                    _vm.SetMode(id);
                    vmOnly.Stop();
                    var sw = Stopwatch.StartNew();
                    await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
                    sw.Stop();
                    Line($"setmode {id}: vm {vmOnly.Elapsed.TotalMilliseconds:0.0} ms + ui " +
                         $"{sw.Elapsed.TotalMilliseconds:0.0} ms mode={_vm.Mode.Id}");
                }
                catch (Exception ex)
                {
                    Line($"setmode {id} threw {ex.GetType().Name}: {ex.Message}");
                }
            }

            // Rebuilding a page twice is what ResetAsync and the mode switch do.
            // Any control cached in a field makes the second build throw.
            var rebuild = typeof(PageBase).GetMethod("Rebuild",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            foreach (var page in _pages.Values)
            {
                var name = page.GetType().Name;
                try
                {
                    rebuild!.Invoke(page, null);
                    Line($"rebuild {name}: ok");
                }
                catch (Exception ex)
                {
                    var real = (ex as System.Reflection.TargetInvocationException)?.InnerException ?? ex;
                    Line($"rebuild {name}: THREW {real.GetType().Name}: {real.Message}");
                }
            }

            var watch = Stopwatch.StartNew();
            for (var i = 0; i < 30; i++) _vm.SetParam("wpm", 20 + i % 10);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            watch.Stop();
            Line($"30 param updates: {watch.Elapsed.TotalMilliseconds:0.0} ms");
        }
        catch (Exception ex)
        {
            Line("FAILED " + ex);
        }
        finally
        {
            Line("done");
            _shutdownComplete = true;
            Close();
        }
    }
}
