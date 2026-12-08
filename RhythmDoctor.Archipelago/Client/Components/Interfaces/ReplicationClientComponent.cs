namespace RhythmDoctor.Archipelago.Client.Components.Interfaces;

internal abstract class ReplicationClientComponent : ClientComponentBase
{
  internal void UpdateRemote(string key, object value)
  {
    // FIXME:
    throw new NotImplementedException();

    // "Specifed cast is not valid"
    // Plugin.Logger.LogInfo($"[{nameof(ReplicationClientComponent)}] Replicating {key} to {value}");
    // _session.DataStorage[Scope.Slot, key] = (DataStorageElement)value;
  }
}
