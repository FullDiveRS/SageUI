using SageUI;
using SageUI.Headless;

namespace SageUI.Tests;

public class DialogAndOverlayTests : IDisposable
{
    HeadlessSession? _session;

    HeadlessSession Create(Widget? content = null)
    {
        _session?.Dispose();
        _session = HeadlessTestSession.CreateFromContent(content ?? Ui.Panel());
        return _session;
    }

    public void Dispose() => _session?.Dispose();

    Point OkButtonCenter(Rect dialog) => new(dialog.Right - 16 - 48, dialog.Bottom - 16 - 17);
    Point CancelButtonCenter(Rect dialog) => new(dialog.Right - 16 - 96 - 8 - 48, dialog.Bottom - 16 - 17);

    [Fact]
    public void MessageBox_Completes_On_Ok()
    {
        var s = Create();
        var window = s.App.Windows[0];
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var task = Dialogs.ShowMessage(window, "Title", "Body");
        _ = task.ContinueWith(_ => done.SetResult());
        s.RunFrames();
        Assert.True(window.Overlays.HasModal);
        var rect = window.Overlays.ModalDialogRect!.Value;
        s.Click(OkButtonCenter(rect).X, OkButtonCenter(rect).Y);
        Assert.True(task.IsCompleted);
        Assert.True(done.Task.Wait(TimeSpan.FromSeconds(5)), "continuation should have run");
        Assert.False(window.Overlays.HasModal);
    }

    [Fact]
    public void Confirm_Returns_True_For_Ok_And_False_For_Cancel()
    {
        var s = Create();
        var window = s.App.Windows[0];
        var okTask = Dialogs.Confirm(window, "Delete?", "Really?", okText: "Delete", danger: true);
        s.RunFrames();
        var rect = window.Overlays.ModalDialogRect!.Value;
        s.Click(OkButtonCenter(rect).X, OkButtonCenter(rect).Y);
        Assert.True(okTask.Result);

        var cancelTask = Dialogs.Confirm(window, "Delete?", "Really?");
        s.RunFrames();
        rect = window.Overlays.ModalDialogRect!.Value;
        s.Click(CancelButtonCenter(rect).X, CancelButtonCenter(rect).Y);
        Assert.False(cancelTask.Result);
    }

    [Fact]
    public void Prompt_Returns_Typed_Text_Or_Null_On_Cancel()
    {
        var s = Create();
        var window = s.App.Windows[0];
        var task = Dialogs.Prompt(window, "Name", "Your name?", "Ada");
        s.RunFrames();
        var rect = window.Overlays.ModalDialogRect!.Value;
        s.KeyPress(Key.Enter); // focused text box submits, but result comes from button; click OK
        s.Click(OkButtonCenter(rect).X, OkButtonCenter(rect).Y);
        Assert.Equal("Ada", task.Result); // Result blocks until the async continuation stored it

        var cancelled = Dialogs.Prompt(window, "Name", "Your name?");
        s.RunFrames();
        rect = window.Overlays.ModalDialogRect!.Value;
        s.KeyPress(Key.Escape);
        Assert.Null(cancelled.Result);
        Assert.True(cancelled.IsCompleted);
    }

    [Fact]
    public void Modal_Blocks_Clicks_To_Window_Content()
    {
        var clicked = 0;
        var button = new Button("Under");
        button.OnClick(() => clicked++);
        var s = Create(Ui.VStack(button));
        var window = s.App.Windows[0];
        _ = Dialogs.ShowMessage(window, "Modal", "Blocked");
        s.RunFrames();
        var c = button.Frame.Center;
        s.Click(c.X, c.Y);
        Assert.Equal(0, clicked);
        // Escape dismisses, after which the button is clickable again.
        s.KeyPress(Key.Escape);
        s.RunFrames();
        s.Click(c.X, c.Y);
        Assert.Equal(1, clicked);
    }

    [Fact]
    public void Toast_Appears_And_Expires_With_Virtual_Time()
    {
        var s = Create();
        var window = s.App.Windows[0];
        window.Overlays.ShowToast("Saved!", ToastSeverity.Success, TimeSpan.FromSeconds(3));
        s.RunFrames();
        Assert.Equal(1, window.Overlays.ToastCount);
        s.AdvanceTime(3500, frames: 4);
        Assert.Equal(0, window.Overlays.ToastCount);
    }

    [Fact]
    public void Menu_Bar_Opens_And_Selects_Items()
    {
        var invoked = "";
        var menuBar = new MenuBar()
            .Add(new Menu("File")
                .AddItem("New", _ => invoked = "new")
                .AddItem("Exit", _ => invoked = "exit"));
        var s = Create(Ui.VStack(menuBar));
        var window = s.App.Windows[0];
        var menuRect = menuBar.Frame;
        s.Click(menuRect.X + 24, menuRect.Center.Y); // click "File"
        var popup = window.Overlays.OpenPopup;
        Assert.NotNull(popup);
        var pf = popup!.Frame;
        s.Click(pf.Center.X, pf.Top + 4 + 14); // first item
        Assert.Equal("new", invoked);
        Assert.Null(window.Overlays.OpenPopup);
    }

    [Fact]
    public void Menu_Popup_Escape_Closes_Without_Invoke()
    {
        var invoked = false;
        var menuBar = new MenuBar().Add(new Menu("File").AddItem("New", _ => invoked = true));
        var s = Create(Ui.VStack(menuBar));
        var menuRect = menuBar.Frame;
        s.Click(menuRect.X + 24, menuRect.Center.Y);
        Assert.NotNull(s.App.Windows[0].Overlays.OpenPopup);
        s.KeyPress(Key.Escape);
        Assert.Null(s.App.Windows[0].Overlays.OpenPopup);
        Assert.False(invoked);
    }
}
