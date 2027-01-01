using System;
using System.Collections;
using System.Collections.Generic;
using FMOD.Studio;
using FMODUnity;
using UnityEngine;
using Utils;
using STOP_MODE = FMOD.Studio.STOP_MODE; // FMODUnity also defines STOP_MODE, so pick one

// These are now FMOD event paths (as shown in Studio's event browser), not clip names.
// Rename them to match whatever you actually call the events.
public static class AudioTracks {
    // BGM
    public const string LullabyForAScrapyard = "event:/Music/Lullaby For a Scrapyard";
    public const string CityOfMold = "event:/Music/City of Mold";
    public const string SunkBeneath = "event:/Music/Sunk Beneath";
    public const string JamiesTheme = "event:/Music/Jamie's Theme";
    public const string TrialBySteel = "event:/Music/Trial By Steel";
    public const string UnclesTheme = "event:/Music/Uncle Beau's Theme";
    public const string CaveSpeak = "event:/Music/Cave Speak";
    public const string FloraExMachina = "event:/Music/Flora Ex Machina";
    public const string IntoTheWind = "event:/Music/Into The Wind";
    public const string Undersound = "event:/Music/Undersound";

    // SFX
    public const string Scrapgun = "event:/SFX/Scrapgun";
    public const string ScrapgunSpecial = "event:/SFX/Scrapgun_Special";
    public const string Reload = "event:/SFX/Reload";
    public const string HarpoonHit = "event:/SFX/Harpoon_Hit";
    public const string HarpoonLaunch = "event:/SFX/Harpoon_Launch";
    public const string HarpoonRetract = "event:/SFX/Harpoon_Retract";
    public const string JamieLand = "event:/SFX/Jamie_Land";
    public const string JamieSlide = "event:/SFX/JamieSlide";      // Multi-instrument 2
    public const string JamieHurt = "event:/SFX/JamieHurt";        // Multi-instrument 4
    public const string MachineBreakdown = "event:/SFX/Machine_Breakdown";
    public const string MachineHitGround = "event:/SFX/Machine_Hit_Ground";
    public const string MachineMalfunction = "event:/SFX/Machine_Malfunction";
    public const string PlantShoot = "event:/SFX/Plant_Shoot";
    public const string Rumble = "event:/SFX/Rumble";
    public const string TaDa = "event:/SFX/Ta_Da!";
    public const string WasteMove = "event:/SFX/Waste_Move";        // Multi-instrument 2
    public const string ArmadilloAttack = "event:/SFX/Armadillo_Attack";
    public const string ArmadilloClose = "event:/SFX/Armadillo_Close";
    public const string ArmadilloOpen = "event:/SFX/Armadillo_Open";
    public const string ButtonPress = "event:/SFX/Button_Press";
    public const string ClockStrikes = "event:/SFX/Clock_Strikes";
    public const string CrabHurt = "event:/SFX/Crab_Hurt";
    public const string CrabSpawn = "event:/SFX/Crab_Spawn";
    public const string Dinky = "event:/SFX/Dinky";                // Multi-instrument 3
    public const string DinkyMutate = "event:/SFX/Dinky_Mutate";
    public const string DinkyScream = "event:/SFX/Dinky_Scream";
    public const string DummyFall = "event:/SFX/Dummy_Fall";
    public const string FlyBoom = "event:/SFX/Fly_Boom";
    public const string GateOpen = "event:/SFX/Gate_Open";
    public const string GlassBreak = "event:/SFX/Glass_Break";

    // AMBIENT
}

public class AudioManager : PersistentSingleton<AudioManager>
{
    // Bus paths in the FMOD Studio mixer
    private const string MusicBusPath = "bus:/Music";
    private const string SfxBusPath = "bus:/SFX";
    private const string AmbientBusPath = "bus:/Ambience";
    private const float BankLoadTimeout = 120f;

    private Bus musicBus, sfxBus, ambientBus;
    private EventInstance bgmInstance, ambientInstance;
    private string currentBgm;
    private string pendingBgm, pendingAmbient;
    private readonly Queue<Action> pendingMixerChanges = new();
    private bool banksReady;
    private bool audioUnavailable;

    public void OnEnable() {
        LevelManager.OnLevelLoaded += OnSceneChange;
    }

    public void OnDisable() {
        LevelManager.OnLevelLoaded -= OnSceneChange;
    }

    protected override void OnAwake() {
        StartCoroutine(InitializeAudio());
    }

    private IEnumerator InitializeAudio() {
        try {
            // Creating FMOD's runtime starts the configured bank loads.
            _ = RuntimeManager.StudioSystem;
        } catch (SystemNotInitializedException exception) {
            DisableAudio(exception.Message);
            yield break;
        }

        float deadline = Time.realtimeSinceStartup + BankLoadTimeout;
        while (!RuntimeManager.HaveAllBanksLoaded && Time.realtimeSinceStartup < deadline) {
            yield return null;
        }

        if (!RuntimeManager.HaveAllBanksLoaded || !RuntimeManager.HaveMasterBanksLoaded) {
            DisableAudio("FMOD master banks could not be loaded.");
            yield break;
        }

        try {
            musicBus = RuntimeManager.GetBus(MusicBusPath);
            sfxBus = RuntimeManager.GetBus(SfxBusPath);
            ambientBus = RuntimeManager.GetBus(AmbientBusPath);
        } catch (BusNotFoundException exception) {
            DisableAudio(exception.Message);
            yield break;
        }

        banksReady = true;
        while (pendingMixerChanges.TryDequeue(out var apply)) {
            apply();
        }
        if (pendingBgm != null) SwitchBGM(pendingBgm);
        if (pendingAmbient != null) PlayAmbient(pendingAmbient);
    }

    private void DisableAudio(string reason) {
        audioUnavailable = true;
        pendingMixerChanges.Clear();
        pendingBgm = pendingAmbient = null;
        Debug.LogWarning($"Audio initialization failed: {reason}", this);
    }

    private void ApplyMixerChange(Action apply) {
        if (banksReady) {
            apply();
        } else if (!audioUnavailable) {
            pendingMixerChanges.Enqueue(apply);
        }
    }

    private void OnDestroy() {
        StopInstance(ref bgmInstance);
        StopInstance(ref ambientInstance);
    }

    private void OnSceneChange(LevelData levelData) {
        var track = levelData.Type switch {
            LevelType.Normal => AudioTracks.CaveSpeak,
            LevelType.Elite => AudioTracks.FloraExMachina,
            LevelType.Secret => AudioTracks.Undersound,
            LevelType.Custom => levelData.SoundTrack, // must now be an FMOD event path
            _ => ""
        };

        if (!string.IsNullOrEmpty(track)) {
            SwitchBGM(track);
        }
    }

    // Stops an event instance with its fade-out, releases it, and clears the handle.
    private static void StopInstance(ref EventInstance instance) {
        if (!instance.isValid()) return;
        instance.stop(STOP_MODE.ALLOWFADEOUT);
        instance.release(); // FMOD frees it once it has finished stopping
        instance = default;
    }

    private static void SetBusVolume(Bus bus, float volume) {
        bus.setVolume(Mathf.Clamp01(volume));
    }

    private static void ToggleBusMute(Bus bus) {
        bus.getMute(out bool muted);
        bus.setMute(!muted);
    }

    private static bool IsBusMuted(Bus bus) {
        bus.getMute(out bool muted);
        return muted;
    }

    //////////////////////////////
    // Background Music Methods //
    //////////////////////////////

    // Starts the specified music event. Does nothing if it's already playing.
    // Fades come from the AHDSR modulator on each music event's master track in Studio.
    public void PlayBGM(string eventPath) {
        SwitchBGM(eventPath);
    }

    // Fades out the current track and starts the new one.
    // Fade-out/in lengths are authored in FMOD (AHDSR attack/release), not in code.
    public void SwitchBGM(string eventPath) {
        if (!banksReady) {
            if (!audioUnavailable) pendingBgm = eventPath;
            return;
        }
        pendingBgm = null;
        if (eventPath == currentBgm && bgmInstance.isValid()) return;

        StopInstance(ref bgmInstance);
        currentBgm = eventPath;
        bgmInstance = RuntimeManager.CreateInstance(eventPath);
        bgmInstance.start();
    }

    // Stops the current music, waiting for the fade-out to finish.
    // Kept as a coroutine so existing `yield return StartCoroutine(StopBGM())` callers still work.
    public IEnumerator StopBGM() {
        pendingBgm = null;
        var instance = bgmInstance;
        bgmInstance = default;
        currentBgm = null;
        if (!instance.isValid()) yield break;

        instance.stop(STOP_MODE.ALLOWFADEOUT);
        PLAYBACK_STATE state;
        do {
            yield return null;
            if (!instance.isValid()) yield break;
            instance.getPlaybackState(out state);
        } while (state != PLAYBACK_STATE.STOPPED);
        instance.release();
    }

    public void PauseBGM() {
        ApplyMixerChange(() => musicBus.setPaused(true));
    }

    public void ResumeBGM() {
        ApplyMixerChange(() => musicBus.setPaused(false));
    }

    public void ToggleBGM() {
        ApplyMixerChange(() => ToggleBusMute(musicBus));
    }

    public void SetBGMVolume(float volume) {
        ApplyMixerChange(() => SetBusVolume(musicBus, volume));
    }

    ///////////////////////////
    // Sound Effects Methods //
    ///////////////////////////

    // Fire-and-forget SFX. Pitch randomization now lives on the event in Studio.
    public void PlaySFX(string eventPath) {
        if (banksReady) RuntimeManager.PlayOneShot(eventPath);
    }

    // Positioned version, for events with a spatializer (enemies, world objects, etc.)
    public void PlaySFX(string eventPath, Vector3 position) {
        if (banksReady) RuntimeManager.PlayOneShot(eventPath, position);
    }

    public void StopSFX() {
        if (banksReady) sfxBus.stopAllEvents(STOP_MODE.IMMEDIATE);
    }

    public void SetSFXVolume(float volume) {
        ApplyMixerChange(() => SetBusVolume(sfxBus, volume));
    }

    public void ToggleSFX() {
        ApplyMixerChange(() => ToggleBusMute(sfxBus));
    }

    public void PlayHurtSound() {
        // The random pick between the hurt clips is done by the event's playlist in Studio.
        PlaySFX(AudioTracks.JamieHurt);
    }

    /////////////////////
    // Ambient Methods //
    /////////////////////

    public void PlayAmbient(string eventPath) {
        if (!banksReady) {
            if (!audioUnavailable) pendingAmbient = eventPath;
            return;
        }
        pendingAmbient = null;
        StopInstance(ref ambientInstance);
        ambientInstance = RuntimeManager.CreateInstance(eventPath);
        ambientInstance.start();
    }

    public void StopAmbient() {
        pendingAmbient = null;
        StopInstance(ref ambientInstance);
    }

    public void SetAmbientVolume(float volume) {
        ApplyMixerChange(() => SetBusVolume(ambientBus, volume));
    }

    public void ToggleAmbient() {
        ApplyMixerChange(() => ToggleBusMute(ambientBus));
    }

    public void ToggleAudio() {
        ToggleBGM();
        ToggleSFX();
        ToggleAmbient();
    }

    public bool IsMuted() {
        return banksReady && IsBusMuted(sfxBus) && IsBusMuted(ambientBus) && IsBusMuted(musicBus);
    }
}
