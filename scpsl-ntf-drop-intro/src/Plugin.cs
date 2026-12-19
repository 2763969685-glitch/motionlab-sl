using System;
using System.Collections.Generic;
using System.Reflection;
using CommandSystem;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using LabApi.Loader;
using LabApi.Loader.Features.Plugins;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

[assembly: AssemblyVersion("3.0.0.0")]
[assembly: AssemblyFileVersion("3.0.0.0")]

namespace NtfDropIntro;

public sealed class NtfDropIntroPlugin : Plugin
{
    public override string Name => "NtfDropIntro";
    public override string Author => "NtfDropSL";
    public override string Description => "SCP:SL 15.0 九尾狐（MTF Epsilon-11）电影级多人增援入场动画";
    public override Version Version => new(3, 0, 0);
    public override Version RequiredApiVersion => new(2, 0, 0);

    public static NtfDropIntroPlugin? Instance { get; private set; }

    public bool TryBeginNtf(Player player, bool compact = false) => _service.TryBeginNtf(player, compact);

    public int BeginNtfWave(IEnumerable<Player> members, bool compact = false)
    {
        if (members == null) throw new ArgumentNullException(nameof(members));
        int accepted = 0;
        foreach (var p in members)
            if (TryBeginNtf(p, compact)) accepted++;
        return accepted;
    }

    public void StopNtf(Player player) => _service.Stop(player);

    private static readonly PropertyInfo? ChangeReasonProp =
        typeof(PlayerChangedRoleEventArgs).GetProperty("ChangeReason");

    private readonly NtfService _service = new();
    private NtfIntroCommand? _command;
    private NtfTickDriver? _driver;

    public override void Enable()
    {
        var handler = Type.GetType("CommandSystem.ClientCommandHandler, Northwood.SCPSL", true)!;
        if (!CommandLoader.TryRegisterCommand(typeof(NtfIntroCommand), handler, out var cmd, Name))
            throw new InvalidOperationException("无法注册 .ntf 客户端命令。");
        _command = (NtfIntroCommand)cmd;

        GameObject? runner = null;
        try
        {
            runner = new GameObject(Name);
            UnityEngine.Object.DontDestroyOnLoad(runner);
            _driver = runner.AddComponent<NtfTickDriver>();
            _driver.Owner = this;
            _command.Owner = this;

            PlayerEvents.Left += OnLeft;
            PlayerEvents.ChangedRole += OnRoleChanged;
            ServerEvents.RoundRestarted += OnClear;
            ServerEvents.Shutdown += OnClear;

            _service.Enable();
            Instance = this;
            Log.Info($"[{Name}] v{Version} 已启用九尾狐增援入场插件 (22.05s 完整版 / 16.72s 精简版)。");
        }
        catch
        {
            if (_driver == null && runner != null) UnityEngine.Object.Destroy(runner);
            Disable();
            throw;
        }
    }

    public override void Disable()
    {
        if (ReferenceEquals(Instance, this)) Instance = null;
        _service.Disable();
        PlayerEvents.Left -= OnLeft;
        PlayerEvents.ChangedRole -= OnRoleChanged;
        ServerEvents.RoundRestarted -= OnClear;
        ServerEvents.Shutdown -= OnClear;

        if (_driver != null)
        {
            _driver.Owner = null;
            UnityEngine.Object.Destroy(_driver.gameObject);
            _driver = null;
        }
        if (_command != null)
        {
            _command.Owner = null;
            CommandLoader.UnregisterCommand(_command);
            _command = null;
        }
    }

    private void OnLeft(PlayerLeftEventArgs ev) => _service.Left(ev.Player);

    private void OnRoleChanged(PlayerChangedRoleEventArgs ev)
    {
        bool respawn = ChangeReasonProp?.GetValue(ev)?.ToString() is "Respawn" or "RespawnMiniwave";
        _service.Changed(ev, respawn);
    }

    private void OnClear() => _service.Reset();

    internal void Tick() => _service.Tick(Time.realtimeSinceStartupAsDouble);

    internal bool RunCommand(Player player, string[] args, out string response) =>
        _service.Command(player, args, out response);
}

public sealed class NtfTickDriver : MonoBehaviour
{
    internal NtfDropIntroPlugin? Owner;
    private void Update() => Owner?.Tick();
}

public sealed class NtfIntroCommand : ICommand
{
    internal const string Usage = ".ntf [full|compact|preview|stop|skip|off|on|mode full|mode compact|lens standard|lens wide]";
    internal NtfDropIntroPlugin? Owner;
    public string Command => "ntf";
    public string[] Aliases => new[] { "e11" };
    public string Description => Usage;

    public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
    {
        if (Owner == null || !Player.TryGet(sender, out var player) || player.IsDestroyed)
        {
            response = "请在游戏内使用 .ntf 命令。";
            return false;
        }
        var args = new string[arguments.Count];
        for (int i = 0; i < arguments.Count; i++)
            args[i] = arguments.Array![arguments.Offset + i];
        return Owner.RunCommand(player, args, out response);
    }
}
