using Newtonsoft.Json.Linq;

namespace RhythmDoctor.Archipelago.Client.Components;

internal sealed class StoryReplicationClientComponent : ReplicationClientComponent
{
  protected override IEnumerable<Type> AssistPatches => [typeof(StoryModeStateReplicationPatch)];

  public override async Task Enable(StoryClient client, ArchipelagoSession session)
  {
    static async Task InitializeSync(ArchipelagoSession session)
    {
      Task paigeStaysTask = session.DataStorage.InitializeAsync(
        Persistence.PaigeStaysKey,
        Persistence.SetPaigeEnding,
        () =>
        {
          bool initialPaigeStaysValue = Plugin.Random.Next() % 2 == 1;
          session.DataStorage[Scope.Slot, Persistence.PaigeStaysKey] = initialPaigeStaysValue;
          return initialPaigeStaysValue;
        }
      );
      Task iansDesktopUnlockedTask = session.DataStorage.InitializeAsync(
        Persistence.IanDesktopLoginKey,
        Persistence.SetIanDesktopLogin,
        () =>
        {
          session.DataStorage[Scope.Slot, Persistence.IanDesktopLoginKey] = false;
          return false;
        }
      );

      Plugin.Logger.LogInfo($"[{nameof(StoryReplicationClientComponent)}] Waiting for initialization to complete...");
      await Task.WhenAll(paigeStaysTask, iansDesktopUnlockedTask);
      Plugin.Logger.LogInfo($"[{nameof(StoryReplicationClientComponent)}] Initialization completed!");
    }

    await base.Enable(client, session);
    await InitializeSync(session);
    session.DataStorage[Scope.Slot, Persistence.PaigeStaysKey].OnValueChanged += ReplicatePaigeStays;
    session.DataStorage[Scope.Slot, Persistence.IanDesktopLoginKey].OnValueChanged += ReplicateIansDesktopUnlocked;
  }

  private static void ReplicatePaigeStays(JToken oldValue, JToken newValue, Dictionary<string, JToken> _)
  {
    Plugin.Logger.LogInfo($"[{nameof(StoryReplicationClientComponent)}] Paige stays {oldValue}->{newValue}");
    Persistence.SetPaigeEnding(newValue.ToObject<bool>());
    StopReplicatingPaigeStays();
  }

  private static void ReplicateIansDesktopUnlocked(JToken oldValue, JToken newValue, Dictionary<string, JToken> _)
  {
    Plugin.Logger.LogInfo($"[{nameof(StoryReplicationClientComponent)}] Ian's desktop unlocked {oldValue}->{newValue}");
    Persistence.SetIanDesktopLogin(newValue.ToObject<bool>());
    StopReplicatingIansDesktopUnlocked();
  }

  internal static void StopReplicatingPaigeStays()
  {
    Plugin.StoryClient.Session!.DataStorage[Scope.Slot, Persistence.PaigeStaysKey].OnValueChanged -=
      ReplicatePaigeStays;
  }

  internal static void StopReplicatingIansDesktopUnlocked()
  {
    Plugin.StoryClient.Session!.DataStorage[Scope.Slot, Persistence.IanDesktopLoginKey].OnValueChanged -=
      ReplicateIansDesktopUnlocked;
  }
}
