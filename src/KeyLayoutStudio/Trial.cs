using System.Globalization;
using KeyLayout.Core;
using KeyLayout.Windows;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KeyLayoutStudio;

public sealed partial class MainPage
{
    private RuntimeStatus? displayed;
    private IReadOnlyList<TargetApp> targets = [];
    private readonly TrialRequests requests = new();
    private TargetApp? Target => Targets.SelectedIndex >= 0 && Targets.SelectedIndex < targets.Count
        ? targets[Targets.SelectedIndex] : null;

    private async void RefreshApps()
    {
        if (!RefreshTargets.IsEnabled) return;
        RefreshTargets.IsEnabled = false;
        try
        {
            var available = await Task.Run(TargetApp.Running);
            if (closing) return;
            string? chosen = Target?.Path;
            targets = available;
            Targets.ItemsSource = targets.Select(app => app.Name).ToArray();
            Targets.SelectedIndex = targets.ToList().FindIndex(app => app.Path == chosen);
        }
        catch (InvalidOperationException)
        {
            Notify("アプリを確認できません。適用先を起動して更新してください。", true);
        }
        finally
        {
            RefreshTargets.IsEnabled = true;
            RefreshEligibility();
        }
    }

    private void TargetChanged(object sender, SelectionChangedEventArgs e) => RefreshEligibility();
    private void DurationChanged(NumberBox sender, NumberBoxValueChangedEventArgs e) => RefreshEligibility();
    private void RefreshTargets_Click(object sender, RoutedEventArgs e) => RefreshApps();

    private void RefreshEligibility()
    {
        if (!ready || closing) return;
        bool available = !requests.Busy && !runtime.Status.IsTrial;
        string? target = Target?.Path;
        bool duration = ValidTime(Duration.Value, 60, 600);
        string script = Current.Script != Script.Kana ? "IMEをオフにしてください。"
            : "Microsoft IMEをひらがなのローマ字入力にしてください。";
        TrialHint.Text = $"「{Current.Name}」を使います。\n{script}\n入力モードは手動で切り替えてください。\n{Availability(keyboard, Current)}";
        TargetPath.Text = target ?? "";
        TargetPath.Visibility = VisibleWhen(target != null);
        TrialError.Text = !Current.Supports(BoardType)
            ? "選択したキーボードにないキーがあります。キーボードと配列を確認してください。"
            : !duration ? "試用時間は60～600秒の整数で入力してください。"
            : target == null ? "適用先は未選択です。アプリを開いて一覧を更新できます。" : "";
        BeginTrial.IsEnabled = available && TrialError.Text.Length == 0;
        Targets.IsEnabled = available;
        Duration.IsEnabled = available;
        TrialError.Visibility = VisibleWhen(TrialError.Text.Length > 0);
        Resume.Visibility = VisibleWhen(target != null && library.Profiles.ContainsKey(target));
        Resume.IsEnabled = available;
        if (target != null && library.Profiles.TryGetValue(target, out var profile))
        {
            TargetPath.Text += $"\n採用済み　{profile.Layout.Name}（{Standard(profile.Board)}）";
        }
    }

    private async void BeginTrial_Click(object sender, RoutedEventArgs e)
    {
        if (Target is not { } target || requests.Busy) return;
        if (!int.TryParse(Duration.Text, CultureInfo.CurrentCulture, out int seconds) || !ValidTime(seconds, 60, 600))
        {
            Notify("試用時間は60～600秒の整数で入力してください。", true);
            return;
        }
        await RequestAsync(() => runtime.BeginAsync(new Profile(target.Path, BoardType, Current), seconds));
    }

    private async void Resume_Click(object sender, RoutedEventArgs e)
    {
        if (Target != null && library.Profiles.TryGetValue(Target.Path, out var profile))
        {
            await RequestAsync(() => runtime.ResumeAsync(profile));
        }
    }

    private async void Adopt_Click(object sender, RoutedEventArgs e)
    {
        if (!runtime.Status.IsTrial) return;
        var adopted = await RequestAsync(runtime.AdoptAsync);
        if (adopted is { IsTrial: false, Reason: StopReason.None, Current: { } profile })
        {
            if (!Persist(library.Adopt(profile))) await RequestAsync(runtime.StopAsync, true);
            else Notify($"{Path.GetFileName(profile.Target)}に「{profile.Layout.Name}」を採用しました。");
            RefreshEligibility();
        }
    }

    private async void Restore_Click(object sender, RoutedEventArgs e) => await RequestAsync(runtime.RestoreAsync);

    internal async void StopAll()
    {
        if (!closing) await RequestAsync(runtime.StopAsync, true);
    }

    private async Task<RuntimeStatus?> RequestAsync(Func<Task<RuntimeStatus>> submit, bool urgent = false)
    {
        try
        {
            return await requests.RunAsync(submit, RefreshRequestControls, urgent);
        }
        catch (InvalidOperationException)
        {
            Notify("入力処理が終了しました。アプリを再起動してください。", true);
            return null;
        }
    }

    private void RefreshRequestControls()
    {
        if (closing) return;
        if (displayed == runtime.Status) RefreshEligibility();
        else RenderStatus();
    }

    private void RenderStatus()
    {
        var state = runtime.Status;
        if (displayed == state) return;
        bool changed = displayed?.Reason != state.Reason;
        displayed = state;
        showStatus(state);
        TrialStatus.Text = state.Current == null ? "停止中"
            : state.IsTrial ? $"試用中　残り{state.SecondsLeft}秒" : state.Attached ? "適用中" : "適用先を待っています";
        ActiveName.Text = state.Current is { } profile
            ? $"{Path.GetFileName(profile.Target)}　{profile.Layout.Name}\n" + (state.Attached ? "入力中の配列を変更しています。" : "選んだアプリの入力欄に移動してください。")
            : "起動時に配列は変更されません。";
        TrialTools.Visibility = VisibleWhen(state.IsTrial);
        if (changed && state.Reason != StopReason.None)
        {
            string message = state.Reason switch
            {
                StopReason.Emergency => "緊急停止しました。配列変更はすべて停止中です。",
                StopReason.Manual => "配列変更を停止しました。",
                StopReason.Expired => "試用時間が終わり、開始前の配列に戻りました。",
                StopReason.Restored => "試用前の配列に戻しました。",
                StopReason.Disconnected => "設定画面が応答しなかったため、配列変更を停止しました。",
                StopReason.SendFailure => "打鍵を送信できなかったため停止しました。入力先と権限を確認してください。",
                StopReason.ShortcutUnavailable => "Ctrl + Alt + F10を登録できません。競合するアプリを閉じて再試行してください。",
                StopReason.Suspended => "スリープに伴い停止しました。必要な配列を再開してください。",
                _ => "配列変更を開始できません。入力先と他の配列変更ツールを確認してください。"
            };
            Notify(message, state.Reason is not (StopReason.Manual or StopReason.Restored or StopReason.Expired));
        }
        RefreshEligibility();
    }
}
