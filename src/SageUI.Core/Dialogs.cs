namespace SageUI;

/// <summary>Ready-made modal dialogs: message boxes, confirms and text prompts.</summary>
public static class Dialogs
{
    /// <summary>Shows a simple message box with an OK button. Awaits until dismissed.</summary>
    public static Task ShowMessage(Window window, string title, string message)
    {
        var dialog = new Dialog
        {
            Title = title,
            Content = new Label(message) { Wrap = true },
            Width = 420,
        };
        dialog.Buttons.Add(new DialogButton("OK") { IsPrimary = true, Value = true });
        return window.Overlays.ShowDialogAsync(dialog);
    }

    /// <summary>Shows an OK/Cancel question. The task resolves to true when OK was clicked.</summary>
    public static Task<bool> Confirm(Window window, string title, string message,
        string okText = "OK", string cancelText = "Cancel", bool danger = false)
    {
        var dialog = new Dialog
        {
            Title = title,
            Content = new Label(message) { Wrap = true },
            Width = 420,
        };
        dialog.Buttons.Add(new DialogButton(cancelText) { Value = false });
        dialog.Buttons.Add(new DialogButton(okText) { IsPrimary = !danger, IsDanger = danger, Value = true });
        return window.Overlays.ShowDialogAsync(dialog).ContinueWith(t => t.Result is true, TaskScheduler.Default);
    }

    /// <summary>
    /// Shows a prompt with a single-line text field. The task resolves to the entered text,
    /// or null when cancelled.
    /// </summary>
    public static Task<string?> Prompt(Window window, string title, string message, string initial = "",
        string okText = "OK", string cancelText = "Cancel")
    {
        var textBox = new TextBox(initial);
        var dialog = new Dialog
        {
            Title = title,
            Content = Ui.VStack(6,
                new Label(message) { Wrap = true },
                textBox),
            Width = 420,
        };
        dialog.Buttons.Add(new DialogButton(cancelText) { Value = null });
        dialog.Buttons.Add(new DialogButton(okText) { IsPrimary = true, Value = true });
        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _ = window.Overlays.ShowDialogAsync(dialog).ContinueWith(t =>
        {
            if (t.Result is true) tcs.TrySetResult(textBox.Text);
            else tcs.TrySetResult(null);
        }, TaskScheduler.Default);
        return tcs.Task;
    }

    /// <summary>Shows an error-styled message box.</summary>
    public static Task ShowError(Window window, string title, string message)
    {
        var dialog = new Dialog
        {
            Title = title,
            Content = Ui.VStack(8,
                new Label(message) { Wrap = true, TextColor = null }),
            Width = 420,
        };
        dialog.Buttons.Add(new DialogButton("OK") { IsDanger = true, Value = true });
        return window.Overlays.ShowDialogAsync(dialog);
    }
}
