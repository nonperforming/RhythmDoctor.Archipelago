namespace RhythmDoctor.Archipelago.Modifiers;

internal abstract class ModifierManagerStoryLevelSelect : ModifierManagerBase, IDisposable
{
  internal ModifierManagerStoryLevelSelect(bool bindDeselectEvent = true)
  {
    if (bindDeselectEvent)
    {
      LogTo.Information("Binding level deselect event");
      Events.Instance.LevelDeselected += OnLevelDeselected;
    }
  }

  private void OnLevelDeselected(object _, EventArgs _1)
  {
    LogTo.Debug("Level deselected");
    ClearAllPreviewModifiers();
  }

  public new void Dispose()
  {
    base.Dispose();
    LogTo.Information("Disposing");
    Events.Instance.LevelDeselected -= OnLevelDeselected;
  }
}
