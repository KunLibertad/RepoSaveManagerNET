using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Photon.Pun;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RepoSaveManagerNET;

/// <summary>
/// Exposes supported values for the loaded run. Rebuilds the editable targets for each request
/// to reject edits to players or items that have disappeared since the last snapshot.
/// </summary>
internal static class LiveGame
{
    // Run currency is stored in thousands and the game can multiply it by 1,000 for display.
    private const int MaximumCurrency = int.MaxValue / 1000;
    private static readonly string SessionId = Guid.NewGuid().ToString("N");

    private static readonly FieldInfo LobbyType = Field<GameManager>("lobbyType");
    private static readonly FieldInfo SaveSlot = Field<StatsManager>("saveFileCurrent");
    private static readonly FieldInfo PlayerHealthNow = Field<PlayerHealth>("health");
    private static readonly FieldInfo PlayerHealthMax = Field<PlayerHealth>("maxHealth");
    private static readonly FieldInfo HealthReady = Field<PlayerHealth>("healthSet");
    private static readonly FieldInfo HealthView = Field<PlayerHealth>("photonView");
    private static readonly FieldInfo PlayerDead = Field<PlayerAvatar>("deadSet");
    private static readonly FieldInfo PlayerName = Field<PlayerAvatar>("playerName");
    private static readonly FieldInfo BatteryItem = Field<ItemBattery>("itemAttributes");
    private static readonly FieldInfo BatteryView = Field<ItemBattery>("photonView");
    private static readonly FieldInfo ItemInstance = Field<ItemAttributes>("instanceName");

    private sealed class Control
    {
        public Control(LiveEditValue value, Action<int> apply)
        {
            Value = value;
            Apply = apply;
        }

        public LiveEditValue Value { get; }
        public Action<int> Apply { get; }
    }

    public static LiveEditResponse Handle(LiveEditRequest request)
    {
        if (!GameManager.instance || !RunManager.instance || !StatsManager.instance || !PunManager.instance)
            return Status("NoRun");

        bool online = SemiFunc.IsMultiplayer();
        if (!SemiFunc.IsMasterClientOrSingleplayer() ||
            (online && (PhotonNetwork.CurrentRoom is null ||
                !string.Equals(LobbyType.GetValue(GameManager.instance)?.ToString(), "Private", StringComparison.Ordinal))))
            return Status("HostOnly");

        bool shop = SemiFunc.RunIsShop();
        bool level = !shop && SemiFunc.RunIsLevel();
        LevelGenerator generator = LevelGenerator.Instance;
        if ((!level && !shop) || !generator || generator.State != LevelGenerator.LevelState.Done)
            return Status("NoRun");

        string slot = (string?)SaveSlot.GetValue(StatsManager.instance) ?? "";
        string context = $"{SessionId}/{SceneManager.GetActiveScene().handle}/{generator.GetInstanceID()}/{slot}";
        if (!string.IsNullOrEmpty(request.Kind) && request.Context != context)
            return Status("Stale");

        List<Control> controls = GetControls(level, online);
        string status = "Ready";
        if (!string.IsNullOrEmpty(request.Kind))
        {
            Control? selected = controls.FirstOrDefault(control =>
                control.Value.Kind == request.Kind && control.Value.Id == request.Id);
            if (selected is null || request.Value < selected.Value.Minimum || request.Value > selected.Value.Maximum)
                return Status("Invalid");

            // Enumeration can take time in a large level. Recheck expiry before mutating game state.
            if (request.ExpiresAt < DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())
                return Status("Stale");

            selected.Apply(request.Value);
            controls = GetControls(level, online);
            status = "Applied";
        }

        return new LiveEditResponse
        {
            Status = status,
            Context = context,
            Slot = slot,
            Values = controls.Select(control => control.Value).ToArray()
        };
    }

    private static List<Control> GetControls(bool level, bool online)
    {
        List<Control> controls = new()
        {
            new Control(new LiveEditValue
            {
                Kind = "Money",
                Value = SemiFunc.StatGetRunCurrency(),
                Maximum = MaximumCurrency
            }, value => SemiFunc.StatSetRunCurrency(value))
        };
        // The game's shop logic intentionally suppresses updating health and battery save stats.
        if (!level)
            return controls;

        if (GameDirector.instance)
            foreach (PlayerAvatar player in GameDirector.instance.PlayerList)
            {
                if (!player || !player.playerHealth || (bool)PlayerDead.GetValue(player)!)
                    continue;
                PlayerHealth health = player.playerHealth;
                if (!(bool)HealthReady.GetValue(health)!)
                    continue;
                int value = (int)PlayerHealthNow.GetValue(health)!;
                int max = (int)PlayerHealthMax.GetValue(health)!;
                var view = (PhotonView?)HealthView.GetValue(health);
                if (value < 1 || max < 1 || (online && (!view || view.ViewID == 0)))
                    continue;
                controls.Add(new Control(new LiveEditValue
                {
                    Kind = "CurrentHealth",
                    Id = ObjectId(player),
                    Name = (string?)PlayerName.GetValue(player) ?? "",
                    Value = value,
                    Minimum = 1,
                    Maximum = max
                }, target =>
                {
                    if (online)
                        view!.RPC(nameof(PlayerHealth.UpdateHealthRPC), RpcTarget.All, target, max, false, false);
                    else
                        health.UpdateHealthRPC(target, max, false, false, default);
                }));
            }

        foreach (ItemBattery battery in UnityEngine.Object.FindObjectsByType<ItemBattery>(FindObjectsSortMode.None))
        {
            var item = (ItemAttributes?)BatteryItem.GetValue(battery);
            var view = (PhotonView?)BatteryView.GetValue(battery);
            if (!item || (online && (!view || view.ViewID == 0)) ||
                ItemInstance.GetValue(item) is not string name || string.IsNullOrEmpty(name))
                continue;
            controls.Add(new Control(new LiveEditValue
            {
                Kind = "ItemBattery",
                Id = ObjectId(battery),
                Name = name,
                Value = Mathf.Clamp(Mathf.FloorToInt(battery.batteryLife), 0, 100),
                Maximum = 100
            }, battery.SetBatteryLife));
        }
        return controls;
    }

    private static FieldInfo Field<T>(string name) =>
        typeof(T).GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new MissingFieldException(typeof(T).Name, name);

    private static string ObjectId(UnityEngine.Object instance) =>
        instance.GetInstanceID().ToString(CultureInfo.InvariantCulture);

    private static LiveEditResponse Status(string status) => new() { Status = status };
}
