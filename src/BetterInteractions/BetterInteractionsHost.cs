using System;
using BepInEx.Unity.IL2CPP;
using KingdomMod.BetterInteractions.Data;
using KingdomMod.BetterInteractions.Hud;
using KingdomMod.ModShared.Core;
using UnityEngine;

namespace KingdomMod.BetterInteractions;

/// <summary>
/// 唯一宿主：1 Hz 采样游玩态与岛号，按会话代次复位两项能力，并驱动 Repaint 绘制。
/// </summary>
/// <remarks>
/// 宿主从插件加载挂到持久对象，换岛/换局只 Reset，不销毁；最终卸载才撤销补丁。
/// </remarks>
public sealed class BetterInteractionsHost : MonoBehaviour
{
    private const float SampleInterval = 1f;
    private const float LanguagePollInterval = 0.25f;

    private readonly NearbyLabel _nearby = new NearbyLabel();

    private float _nextLanguagePoll;
    private float _nextSample;
    private bool _playing;
    private bool _wasPlaying;
    private int _land;
    private int _generation;
    private bool _yieldLogged;
    private bool _identityLogged;

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        SyncLanguage();
    }

    private void Update()
    {
        var now = Time.unscaledTime;
        if (now >= _nextLanguagePoll)
        {
            _nextLanguagePoll = now + LanguagePollInterval;
            SyncLanguage();
        }
        if (now < _nextSample) return;
        _nextSample = now + SampleInterval;
        Sample();
    }

    /// <summary>语言码变化时清逐槽文本与锚点缓存，下一次 Repaint 用新词条重画。</summary>
    private void SyncLanguage()
    {
        if (!InteractionLocale.Sync(Plugin.ReadGameLanguage())) return;
        _nearby.Reset();
        Plugin.Instance?.Log.LogInfo("[BetterInteractions] 语言已切换：" + InteractionLocale.Code // i18n-exempt: 日志
            + (InteractionLocale.English ? "（英文）" : "（中文）"));
    }

    /// <summary>采样游玩态、生成态与岛号；首次 0→真岛号不额外复位。</summary>
    internal void Sample()
    {
        bool playing = false;
        int land = 0;
        var generating = false;
        try
        {
            var managers = Managers._Inst;
            if (managers && managers.game)
            {
                var game = managers.game;
                playing = game.state == Game.State.Playing || game.state == Game.State.NetworkClientPlaying;
                land = game.currentLand + 1;
            }
            generating = Level.isGenerating;
        }
        catch (Exception ex)
        {
            Plugin.Instance?.Log.LogWarning("[BetterInteractions] 会话采样失败：" + ex.Message); // i18n-exempt: 日志
            return;
        }
        if (generating) return;

        var reset = false;
        if (_land == 0 && land != 0)
        {
            _land = land;
        }
        else if (land != _land)
        {
            _land = land;
            _wasPlaying = false;
            reset = true;
        }
        if (playing && !_wasPlaying) reset = true;
        _wasPlaying = playing;
        _playing = playing;
        if (!reset)
        {
            if (playing && !_identityLogged) _identityLogged = LogSession(land);
            return;
        }

        _generation++;
        HoldBuy.ResetAll();
        _nearby.Reset();
        _identityLogged = false;
    }

    /// <summary>会话起点记一行两席位的在场/本地控制权，用于确认补丁只作用于本机玩家。</summary>
    /// <remarks>玩家尚未生成时返回 false，下一次采样重试；只在会话复位后尝试一次成功。</remarks>
    private bool LogSession(int land)
    {
        try
        {
            var managers = Managers._Inst;
            if (!managers) return false;
            var kingdom = managers.kingdom;
            if (kingdom == null) return false;
            var p1 = kingdom.playerOne;
            var p2 = kingdom.playerTwo;
            var p1Present = p1 && p1.gameObject.activeInHierarchy;
            var p2Present = p2 && p2.gameObject.activeInHierarchy;
            if (!p1Present && !p2Present) return false;
            var p1Local = p1Present && p1.hasLocalAuthority;
            var p2Local = p2Present && p2.hasLocalAuthority;
            var pid = p1Local ? p1.playerId : (p2Local ? p2.playerId : -1);
            var state = managers.game ? managers.game.state.ToString() : "no-game";
            Plugin.Instance?.Log.LogInfo("[BetterInteractions] 会话：" + state + " land=" + land
                + " p1=" + (p1Present ? 1 : 0) + "/" + (p1Local ? 1 : 0)
                + " p2=" + (p2Present ? 1 : 0) + "/" + (p2Local ? 1 : 0)
                + " pid=" + pid); // i18n-exempt: 日志
            return true;
        }
        catch (Exception ex)
        {
            Plugin.Instance?.Log.LogWarning("[BetterInteractions] 会话身份采样失败：" + ex.Message); // i18n-exempt: 日志
            return false;
        }
    }

    /// <summary>只在正常 Repaint 绘制；F5 配置菜单打开时无条件让位。</summary>
    public void OnGUI()
    {
        if (ConfigMenuProbe.MenuOpen())
        {
            if (!_yieldLogged)
            {
                _yieldLogged = true;
                Plugin.Instance?.Log.LogInfo("[BetterInteractions] 配置菜单已打开：附近标签让位"); // i18n-exempt: 日志
            }
            return;
        }
        _yieldLogged = false;
        if (!_playing || Event.current.type != EventType.Repaint) return;
        _nearby.Draw(_generation);
    }

    private void OnDestroy()
    {
        HoldBuy.ResetAll();
        _nearby.Reset();
        Plugin.Harmony?.UnpatchSelf();
        Plugin.Harmony = null;
        HoldBuy.Instance = null;
        Plugin.Instance = null;
    }
}
