using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using CommandSystem;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using LabApi.Loader;
using LabApi.Loader.Features.Plugins;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

namespace Orbital07;

public sealed class OrbitalPlugin : Plugin
{
    public override string Name => "Orbital07";
    public override string Author => "Orbital07";
    public override string Description => "ORBITAL-07 轨道站、FERRY-02 摆渡号与 POD-01 展示模型";
    public override Version Version => new(1, 1, 1);
    public override Version RequiredApiVersion => new(2, 0, 0);

    private static readonly Type PlayerType = typeof(Player);
    private static readonly MethodInfo Resolve = PlayerType.GetMethod("Get", new[] { typeof(ICommandSender) })!;
    private static readonly Type Permissions = PlayerType.GetProperty("Role")!.PropertyType.Assembly
        .GetType("PlayerPermissions", true)!;
    private static readonly PropertyInfo? ConnectionProp = PlayerType.GetProperty("Connection");
    private static readonly MethodInfo Has = PlayerType.GetMethod("HasPermission", new[] { Permissions })!;
    private static readonly object[] Required = { Enum.Parse(Permissions, "PlayersManagement") };
    private OrbitalCommand? command;
    private GameObject? driver;
    private Exhibit station = null!, ferry = null!;
    private Display? live;

    public override void Enable()
    {
        if (command != null) return;
        if (Resolve == null || Has == null) throw new NotSupportedException("LabAPI 2 player API unavailable.");
        station = new Exhibit("ORBITAL-07", "Orbital07.csv", new Vector3(0, 0, 9), 70.7f, 51);
        ferry = new Exhibit("FERRY-02", "Ferry02.csv", new Vector3(0, -5, 0), 48, 36);
        PrimitiveTypes.Bind();
        var raEntries = CommandLoader.CommandHandlers
            .Where(p => p.Key.FullName == "CommandSystem.RemoteAdminCommandHandler")
            .SelectMany(p => p.Value)
            .ToArray();
        if (raEntries.Length != 1)
            throw new InvalidOperationException($"Expected 1 RemoteAdminCommandHandler, found {raEntries.Length}.");
        var handler = raEntries[0];
        var candidate = new OrbitalCommand(this);
        if (handler.TryGetCommand(candidate.Command, out _) ||
            !CommandLoader.TryRegisterCommand(candidate, handler, Name))
            throw new InvalidOperationException("RA command orbital07 unavailable.");
        command = candidate;
        try
        {
            driver = new GameObject("Orbital07.Controller");
            UnityEngine.Object.DontDestroyOnLoad(driver);
            driver.AddComponent<OrbitalDriver>().Owner = this;
            ServerEvents.RoundEnded += Ended;
            ServerEvents.RoundRestarted += Clear;
            ServerEvents.WaitingForPlayers += Clear;
            ServerEvents.Shutdown += Clear;
            Log.Info($"[Orbital07] 就绪，轨道站 {station.Parts.Length} 件，摆渡号 {ferry.Parts.Length} 件。RA 输入 orbital07 show 或 orbital07 ferry");
        }
        catch { Disable(); throw; }
    }

    public override void Disable()
    {
        ServerEvents.RoundEnded -= Ended;
        ServerEvents.RoundRestarted -= Clear;
        ServerEvents.WaitingForPlayers -= Clear;
        ServerEvents.Shutdown -= Clear;
        Clear();
        if (driver != null) UnityEngine.Object.Destroy(driver);
        driver = null;
        if (command != null) CommandLoader.UnregisterCommand(command);
        command = null;
    }

    private void Ended(RoundEndedEventArgs _) => Clear();
    private void Clear()
    {
        var old = live;
        live = null;
        old?.Dispose();
    }

    internal void Step()
    {
        if (live == null) return;
        try { live.Step(Time.realtimeSinceStartup); }
        catch (Exception ex)
        {
            Clear();
            Log.Error("[Orbital07] 已停止装配或运动 " + ex);
        }
    }

    private sealed class OrbitalCommand(OrbitalPlugin owner) : ICommand
    {
        public string Command => "orbital07";
        public string[] Aliases => Array.Empty<string>();
        public string Description => "orbital07 show [0.10–0.20] | ferry [0.10–0.20] | release | dock | clear | status";

        public bool Execute(ArraySegment<string> args, ICommandSender sender, out string response)
        {
            if (owner.command != this || Resolve.Invoke(null, new object[] { sender }) is not Player player ||
                player.IsDestroyed || (ConnectionProp != null && ConnectionProp.GetValue(player) == null) ||
                !player.IsPlayer || !player.IsReady || Has.Invoke(player, Required) is not true)
            {
                response = "请使用具备玩家管理权限的游戏内 RA。";
                return false;
            }
            string action = args.Count == 0 ? "status" : args.Array![args.Offset].ToLowerInvariant();
            response = Description;
            if (args.Count > (action is "show" or "ferry" ? 2 : 1)) return false;
            switch (action)
            {
                case "status":
                    response = owner.live?.Status ?? "未生成。 " + Description;
                    return true;
                case "clear":
                    owner.Clear();
                    response = "展示已清理。";
                    return true;
                case "ferry":
                case "show":
                    if (owner.live != null) { response = "已有展示，先执行 orbital07 clear。"; return false; }
                    if (!player.IsAlive || player.Camera == null)
                    { response = "请从存活角色的第一人称视角生成。"; return false; }
                    float ratio = .12f;
                    if (args.Count == 2 && (!float.TryParse(args.Array![args.Offset+1],
                        NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out ratio) ||
                        !(ratio >= .10f && ratio <= .20f))) return false;
                    var direction = player.Camera.forward;
                    direction.y = 0;
                    if (!(direction.sqrMagnitude > .001f))
                    { response = "请平视前方空地。"; return false; }
                    direction = direction.normalized;
                    var model = action == "ferry" ? owner.ferry : owner.station;
                    var center = player.Camera.position + direction * (ratio * model.Distance) + Vector3.up * (ratio * 6);
                    if (!(center.sqrMagnitude < 1e8f)) { response = "无效相机位置。"; return false; }
                    var face = Quaternion.LookRotation(direction * -1f, Vector3.up);
                    owner.live = new Display(model, center, face, ratio);
                    response = $"正在分批生成 {model.Name}，跨度 {model.Span*ratio:0.00} 米。输入 orbital07 status 查看进度。";
                    return true;
                case "release":
                case "dock":
                    if (owner.live == null) { response = "先执行 orbital07 show 或 orbital07 ferry。"; return false; }
                    return owner.live.Move(action == "release", Time.realtimeSinceStartup, out response);
                default: return false;
            }
        }
    }
}

public sealed class OrbitalDriver : MonoBehaviour
{
    internal OrbitalPlugin? Owner;
    private void Update() => Owner?.Step();
}
