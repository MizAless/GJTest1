using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BulletContainer : MonoBehaviour
{
    [SerializeField] float _reloadTime = 1;
    [SerializeField] int _maxBullets = 6;
    public int MaxBullets => Cartridges?.Length ?? _maxBullets;
    public int Used { get; private set; }
    public int BulletsRemaining => MaxBullets - Used;
    public bool IsReloading { get; private set; }
    public float ReloadProgress => IsReloading
        ? Mathf.Clamp01((Time.time - _reloadStartedAt) / Mathf.Max(_activeReloadDuration, 0.001f))
        : 0f;
    public AmmoItem[] Cartridges { get; private set; }
    public AmmoItem[] Sockets { get; private set; }
    public CombatProfile[] Profiles { get; private set; }
    public event Action Shooted;
    public event Action Reloaded;
    public event Action ReloadFinished;
    public event Action<int,int> Transferred;
    public event Action<int, int> CombatTransferred;
    public event Action<int, int, float> ReloadTransferred;

    private readonly struct ReloadTransfer
    {
        public readonly int Source;
        public readonly int Target;
        public readonly AmmoItem Layer;

        public ReloadTransfer(int source, int target, AmmoItem layer)
        {
            Source = source;
            Target = target;
            Layer = layer;
        }
    }
    private sealed class RuntimeGrant
    {
        public int Target;
        public AmmoProperties Properties;
    }

    private readonly List<RuntimeGrant> _runtimeGrants = new List<RuntimeGrant>();
    private bool _silentRefresh;
    private float _reloadStartedAt;
    private float _activeReloadDuration;
    public bool Initialized => Cartridges != null;
    public void Init()
    {
        if (Initialized)
        {
            return;
        }
        Cartridges = new AmmoItem[MaxBullets];
        Sockets = new AmmoItem[MaxBullets];
        for (int slot = 0; slot < MaxBullets; slot++)
        {
            Cartridges[slot] = AmmoItem.Ordinary();
        }
        Cartridges[0] = AmmoGenerator.Generate(module: false, starter: true);
        int startingModuleSlot = UnityEngine.Random.Range(0, MaxBullets);
        Sockets[startingModuleSlot] = AmmoGenerator.Generate(module: true, starter: true);
        Rebuild();
    }
    public void Install(int slot, AmmoItem item, bool module)
    {
        if (module) Sockets[slot] = item; else Cartridges[slot] = item;
        Rebuild();
    }
    public void SwapCartridges(int a, int b)
    {
        if (a != b)
        {
            GameAudio.Play(SoundCue.Swap);
        }
        var old = Cartridges[a]; Cartridges[a] = Cartridges[b]; Cartridges[b] = old; Rebuild();
    }
    public IEnumerable<AmmoItem> Layers(int i)
    {
        foreach (AmmoItem layer in Cartridges[i].CombatLayers())
        {
            yield return layer;
        }
        if (Sockets[i] != null)
        {
            yield return Sockets[i];
        }
    }
    public int Next(int n) => (n + MaxBullets) % MaxBullets;
    public IEnumerable<int> Destinations(int i, AmmoTrigger trigger)
    {
        if (trigger == AmmoTrigger.ReloadNext || trigger == AmmoTrigger.ShotNext || trigger == AmmoTrigger.ShotNextEffect) yield return Next(i+1);
        if (trigger == AmmoTrigger.ReloadPrevious || trigger == AmmoTrigger.ShotPrevious) yield return Next(i-1);
        if (trigger == AmmoTrigger.ReloadTwo || trigger == AmmoTrigger.ShotTwo) { yield return Next(i+1); yield return Next(i+2); }
        if (trigger == AmmoTrigger.ReloadAll) for (int n = 1; n < MaxBullets; n++) yield return Next(i+n);
    }
    public void Grant(int source, int target, AmmoItem layer)
    {
        Profiles[target].Apply(layer.Properties);
        _runtimeGrants.Add(new RuntimeGrant { Target = target, Properties = layer.Properties.Copy() });
        NotifyTransfer(source, target);
    }

    internal void NotifyTransfer(int source, int target)
    {
        if (_silentRefresh)
        {
            return;
        }

        Transferred?.Invoke(source, target);
        CombatTransferred?.Invoke(source, target);
    }

    public void GetTriggerTargets(int source, ISet<int> targets)
    {
        targets.Clear();
        foreach (AmmoItem layer in Layers(source))
        {
            if (layer.Trigger == AmmoTrigger.ReloadRepeat)
            {
                int previous = Next(source - 1);
                foreach (AmmoItem original in RepeatedReloadLayers(previous, layer))
                {
                    targets.Add(previous);
                    targets.UnionWith(Destinations(previous, original.Trigger));
                }
            }
            else
            {
                targets.UnionWith(Destinations(source, layer.Trigger));
            }
        }
        targets.Remove(source);
    }

    private IEnumerable<AmmoItem> RepeatedReloadLayers(int previous, AmmoItem repeat)
    {
        foreach (AmmoItem original in Layers(previous))
        {
            // The linking intrinsic repeats only another intrinsic. Rolled repeat
            // can also repeat reload triggers from affixes or the socket module.
            if ((!repeat.IsTriggerPayload || original.IsTriggerPayload) && IsReloadGrant(original.Trigger))
            {
                yield return original;
            }
        }
    }

    private static bool IsReloadGrant(AmmoTrigger trigger)
    {
        return trigger >= AmmoTrigger.ReloadNext && trigger <= AmmoTrigger.ReloadAll;
    }

    internal void ResetAfterWaveSkip()
    {
        IsReloading = false;
        Rebuild();
    }

    public void Rebuild()
    {
        Used = 0;
        _runtimeGrants.Clear();
        BuildProfiles();
        Reloaded?.Invoke();
    }

    // Recalculate equipment without refilling chambers or replaying presentation events.
    // Shot-time transfers remain snapshots of the payload that actually fired.
    public void RefreshProfiles()
    {
        if (!Initialized)
        {
            return;
        }
        _silentRefresh = true;
        try
        {
            BuildProfiles();
            foreach (RuntimeGrant grant in _runtimeGrants)
            {
                Profiles[grant.Target].Apply(grant.Properties);
            }
        }
        finally
        {
            _silentRefresh = false;
        }
    }

    private void BuildProfiles()
    {
        BuildBaseProfiles();
        foreach (ReloadTransfer transfer in GetReloadTransfers())
        {
            ApplyReloadTransfer(transfer);
        }
    }

    private void BuildBaseProfiles()
    {
        Profiles = new CombatProfile[MaxBullets];
        for (int slot = 0; slot < MaxBullets; slot++)
        {
            Profiles[slot] = new CombatProfile();
            foreach (AmmoItem layer in Layers(slot))
            {
                if (!layer.IsTriggerPayload)
                {
                    Profiles[slot].Apply(layer.Properties);
                }
            }
        }
    }

    private IEnumerable<ReloadTransfer> GetReloadTransfers()
    {
        for (int slot = 0; slot < MaxBullets; slot++)
        {
            foreach (AmmoItem layer in Layers(slot))
            {
                if (layer.Trigger == AmmoTrigger.ReloadRepeat)
                {
                    int previous = Next(slot - 1);
                    bool announcedRepeat = false;
                    foreach (AmmoItem original in RepeatedReloadLayers(previous, layer))
                    {
                        if (!announcedRepeat)
                        {
                            yield return new ReloadTransfer(slot, previous, null);
                            announcedRepeat = true;
                        }
                        foreach (int target in Destinations(previous, original.Trigger))
                        {
                            yield return new ReloadTransfer(previous, target, original);
                        }
                    }
                }
                else if (IsReloadGrant(layer.Trigger))
                {
                    foreach (int target in Destinations(slot, layer.Trigger))
                    {
                        yield return new ReloadTransfer(slot, target, layer);
                    }
                }
            }
        }
    }

    private void ApplyReloadTransfer(ReloadTransfer transfer)
    {
        if (transfer.Layer != null)
        {
            Profiles[transfer.Target].Apply(transfer.Layer.Properties);
        }
        if (!_silentRefresh)
        {
            Transferred?.Invoke(transfer.Source, transfer.Target);
        }
    }

    public bool BeginShot(out int slot)
    {
        slot = Used;
        if (!Initialized || IsReloading || Used >= MaxBullets) return false;
        Used++; Shooted?.Invoke(); return true;
    }
    public IEnumerator Reload()
    {
        if (IsReloading)
        {
            yield break;
        }

        float duration = Mathf.Max(0f, _reloadTime);
        float start = Time.time;
        _reloadStartedAt = start;
        _activeReloadDuration = duration;
        IsReloading = true;
        GameAudio.Play(SoundCue.Reload, transform.position);
        _runtimeGrants.Clear();
        BuildBaseProfiles();
        List<ReloadTransfer> transfers = new List<ReloadTransfer>(GetReloadTransfers());

        // All actions share one clock so frame rounding does not extend the reload.
        try
        {
            for (int index = 0; index < transfers.Count; index++)
            {
                ReloadTransfer transfer = transfers[index];
                float end = start + duration * (index + 1) / transfers.Count;
                ApplyReloadTransfer(transfer);
                ReloadTransferred?.Invoke(transfer.Source, transfer.Target, Mathf.Max(0f, end - Time.time));
                while (Time.time < end)
                {
                    yield return null;
                }
            }

            while (Time.time < start + duration)
            {
                yield return null;
            }
            Used = 0;
        }
        finally
        {
            IsReloading = false;
        }

        Reloaded?.Invoke();
        ReloadFinished?.Invoke();
        GameAudio.Play(SoundCue.ReloadClose, transform.position);
    }
}
