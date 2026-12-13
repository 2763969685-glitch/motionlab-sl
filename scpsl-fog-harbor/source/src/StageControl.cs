using System;
using System.Collections.Generic;
using System.Linq;
using CommandSystem;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Features.Wrappers;
using Log = LabApi.Features.Console.Logger;

namespace TandemEntry;

public sealed partial class FogPlugin
{
    private readonly List<CaptainStage> stages = new();
    private CaptainStage? previewStage;
    private bool ownsLock;
    private string StageStatus => $"实景 {stages.Count} 场，{stages.Sum(s => s.Count)} 人。回合锁 {(ownsLock ? "试映临时锁" : Round.IsLocked ? "外部锁" : "未锁")}。";

    private void RoundStarts(RoundStartingEventArgs _) => Reset();

    private CaptainStage? Watching(Player player)
    {
        for (int i = 0; i < stages.Count; ++i)
            if (stages[i].Contains(player)) return stages[i];
        return null;
    }

    private void BeforeChange(PlayerChangingRoleEventArgs e) => LeaveStage(e.Player, true);

    private bool LeaveStage(Player p, bool connected)
    {
        var stage = Watching(p);
        if (stage == null || !stage.Leave(p, connected)) return false;
        if (stage.Count == 0) EndStage(stage);
        return true;
    }

    private void Visibility(PlayerValidatedVisibilityEventArgs e)
    {
        // 同席真人共享眼点，只隐藏彼此。角色演员和其他插件原有的可见性决策不变。
        if (stages.Count == 0 || !e.IsVisible || e.Player == e.Target) return;
        if (Watching(e.Player)?.Contains(e.Target) == true) e.IsVisible = false;
    }

    private void ChangingItem(PlayerChangingItemEventArgs e)
    {
        if (e.NewItem != null && Watching(e.Player) != null) e.IsAllowed = false;
    }

    private void BeforeEndCheck(RoundEndingConditionsCheckEventArgs _)
    {
        // 自动入场不写回合锁，不拦截自然结算。仅手动试映使用并检查原有的锁。
        if (previewStage != null && !Round.IsLocked)
        {
            ownsLock = false;
            EndStage(previewStage);
        }
    }

    private CaptainStage CreateStage()
    {
        int slot = 0;
        while (stages.Exists(s => s.Slot == slot)) ++slot;
        var stage = new CaptainStage(slot);
        stages.Add(stage);
        return stage;
    }

    private void StartReinforcements(Player[] roster, float now)
    {
        if (roster.Length == 0) return;
        var actors = roster.Where(p => IsNtf(p.Role)).ToArray();
        int maxStages = Math.Max(1, Math.Min(4, Config.MaxConcurrentStages));
        if (Config.EnableCaptainStage && Round.IsRoundInProgress && actors.Length != 0)
        {
            if (stages.Count >= maxStages)
            {
                Log.Warn($"[TandemEntry] 当前并发实景已达上限 {maxStages}，本波改播轻量 HUD 简报。");
            }
            else
            {
                // 先登记再建场。不同波次各自从第零秒开始，互不打断。
                var show = CreateStage();
                try
                {
                    show.Begin();
                    show.Admit(actors, Config);
                    if (show.Count == 0) EndStage(show);
                }
                catch (Exception ex)
                {
                    Log.Warn("[TandemEntry] 增援实景无法启动，收回布景并改播个人简报。" + ex.Message);
                    EndStage(show);
                }
            }
        }
        // 专服关闭舞台、个别座位不可用、用户另行配置的非 NTF 角色仍可使用普通简报。
        Start(roster.Where(p => Ready(p) && p.IsAlive && !Busy(p)).ToArray(), now + .15f);
    }

    internal bool StageCommand(ICommandSender sender, string operation, out string response)
    {
        if (operation == "stop")
        {
            if (stages.Count == 0 && !ownsLock)
            {
                response = "当前没有实景。";
                return false;
            }
            FinishStage();
            response = "已结束所有实景。" + LockMessage();
            return true;
        }
        if (operation != "")
        {
            response = "fogin stage 供管理员单人试映。fogin stage stop 结束所有实景。九尾狐刷新自动入场。";
            return false;
        }
        if (!Config.EnableCaptainStage)
        {
            response = "实景已在配置中关闭。可用 .fogin 查看个人 HUD。";
            return false;
        }
        if (stages.Count != 0 || ownsLock)
        {
            response = "实景正在播放，暂不能开启试映。";
            return false;
        }
        if (!Round.IsRoundInProgress)
        {
            response = "请在已开始的回合内使用。";
            return false;
        }
        if (!Round.IsLocked && !sender.CheckPermission(PlayerPermissions.RoundEvents))
        {
            response = "手动试映临时锁局还需 RoundEvents 权限。自动增援无需权限。";
            return false;
        }
        if (!Player.TryGet(sender, out var viewer) || viewer == null || !Ready(viewer))
        {
            response = "仅支持从游戏内 RA 自己进入试映。";
            return false;
        }
        if (Busy(viewer))
        {
            response = "你正在观看入场动画。";
            return false;
        }
        var stage = previewStage = CreateStage();
        try
        {
            if (!Round.IsLocked)
            {
                ownsLock = true;
                Round.IsLocked = true;
                if (!Round.IsLocked) throw new InvalidOperationException("回合锁不可用。");
            }
            stage.Begin();
            stage.AdmitPreview(viewer, Config.UseHintServiceMeow, Config.ClearNativeHintOnExit);
            response = (ownsLock ? "试映临时锁局，退出自动解锁。" : "保留原有回合锁。") +
                "已进入试映，关闭 RA 平视前方。用 .fogin stop 退出。";
            return true;
        }
        catch (Exception ex)
        {
            EndStage(stage);
            response = "未能进入摄影棚。" + ex.Message + LockMessage();
            return false;
        }
    }

    private string LockMessage() => ownsLock ? "请用 fogin stage stop 重试释放试映锁。" :
        Round.IsLocked ? "外部回合锁未改变。" : "回合未锁定。";

    private void UpdateStage(float now)
    {
        if (stages.Count == 0 && !ownsLock) return;
        if (!Round.IsRoundInProgress) { FinishStage(); return; }
        for (int i = stages.Count - 1; i >= 0; --i)
        {
            var stage = stages[i];
            try
            {
                if (stage == previewStage && !Round.IsLocked) ownsLock = false;
                else if (stage.Advance(now, Config, audio, minimal)) continue;
            }
            catch (Exception ex) { Log.Warn("[TandemEntry] 本场实景异常，正在回收。" + ex.Message); }
            EndStage(stage);
        }
        if (previewStage == null && ownsLock) ReleasePreviewLock();
    }

    private void EndStage(CaptainStage stage)
    {
        // 移除名单后再销毁假人。假人离场事件不会递归清理其他观众。
        if (!stages.Remove(stage)) return;
        bool manual = stage == previewStage;
        if (manual) previewStage = null;
        try { stage.Dispose(); }
        finally { if (manual) ReleasePreviewLock(); }
    }

    private void FinishStage()
    {
        while (stages.Count != 0) EndStage(stages[stages.Count - 1]);
        if (ownsLock) ReleasePreviewLock();
    }

    private void ReleasePreviewLock()
    {
        for (int attempt = 0; ownsLock && attempt < 2; attempt++)
        {
            try
            {
                if (Round.IsLocked) Round.IsLocked = false;
                ownsLock = Round.IsLocked;
            }
            catch (Exception ex) { Log.Warn("[TandemEntry] 恢复试映锁遇到异常。" + ex.Message); }
        }
        if (ownsLock) Log.Warn("[TandemEntry] 试映锁未能恢复，请检查回合锁并用 fogin stage stop 重试。");
    }
}
