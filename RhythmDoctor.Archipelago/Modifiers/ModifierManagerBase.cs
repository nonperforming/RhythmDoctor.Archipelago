namespace RhythmDoctor.Archipelago.Modifiers;

internal abstract class ModifierManagerBase : IDisposable
{
#if DEBUG // so DebugMenu can see inside

  protected internal List<IModifier> _chosenModifiers = [];
  protected internal List<IModifier> _compatibleModifiers = [];
  protected internal List<IModifier> _previewModifiers = [];
  protected internal List<IModifier> _activeModifiers = [];
  protected internal Dictionary<IModifier, float> _modifierToStrength = [];
#else
  protected List<IModifier> _chosenModifiers = [];
  protected List<IModifier> _compatibleModifiers = [];
  protected List<IModifier> _previewModifiers = [];
  protected List<IModifier> _activeModifiers = [];
  protected Dictionary<IModifier, float> _modifierToStrength = [];
#endif

  /// <summary>
  /// Attempts to add a modifier to <see cref="_chosenModifiers"/>.
  /// </summary>
  /// <param name="modifierUid">UID of the modifier to add.</param>
  /// <returns>True if the modifier was added.</returns>
  public bool TryAddModifier(string modifierUid)
  {
    // Check if modifier UID is valid.
    if (!ModifierRegistry.TryGetModifier(modifierUid, out IModifier modifier))
    {
      Plugin.Logger.LogWarning(
        $"[{nameof(ModifierManagerBase)}] Attempted to add non-existant modifier {modifierUid}, ignoring"
      );
      return false;
    }

    return TryAddModifier(modifier);
  }

  /// <summary>
  /// Attempts to add a modifier to <see cref="_chosenModifiers"/>.
  /// </summary>
  /// <param name="modifier">Modifier to add.</param>
  /// <returns>True if the modifier was added.</returns>
  public bool TryAddModifier(IModifier modifier)
  {
    // Check if modifier is duplicated.
    if (_chosenModifiers.Contains(modifier))
    {
      Plugin.Logger.LogWarning(
        $"[{nameof(ModifierManagerBase)}] Attempted to add already existing modifier {modifier.Uid}, ignoring"
      );
      return false;
    }

    Plugin.Logger.LogInfo($"[{nameof(ModifierManagerBase)}] Adding modifier {modifier.Uid}");
    _chosenModifiers.Add(modifier);
    return true;
  }

  public virtual void ClearAllChosenModifiers()
  {
    Plugin.Logger.LogInfo($"[{nameof(ModifierManagerBase)}] Clearing all chosen modifiers");
    _chosenModifiers.Clear();
  }

  public virtual void ClearAllCompatibleModifiers()
  {
    Plugin.Logger.LogInfo($"[{nameof(ModifierManagerBase)}] Clearing all compatible modifiers");
    _compatibleModifiers.Clear();
    _modifierToStrength.Clear();
  }

  public virtual void ClearAllPreviewModifiers()
  {
    Plugin.Logger.LogInfo($"[{nameof(ModifierManagerBase)}] Clearing all preview modifiers");
    foreach (IModifier modifier in _previewModifiers)
    {
      modifier.PreviewEnd();
    }
    _previewModifiers.Clear();
    _modifierToStrength.Clear();
  }

  public virtual void ClearAllActiveModifiers()
  {
    Plugin.Logger.LogInfo($"[{nameof(ModifierManagerBase)}] Clearing all active modifiers");
    foreach (IModifier modifier in _activeModifiers)
    {
      modifier.ActiveEnd();
    }
    _activeModifiers.Clear();
    _modifierToStrength.Clear();
  }

  public void ClearAllModifiers()
  {
    Plugin.Logger.LogInfo($"[{nameof(ModifierManagerBase)}] Clearing all modifiers");
    ClearAllCompatibleModifiers();
    ClearAllChosenModifiers();
    ClearAllPreviewModifiers();
    ClearAllActiveModifiers();
    _modifierToStrength.Clear();
  }

  /// <summary>
  /// Promotes any compatible modifiers in chosen to compatible..
  /// </summary>
  /// <param name="level">Level to check against for compatibility.</param>
  /// <returns>True if any modifiers were promoted to a compatible modifier.</returns>
  protected internal virtual bool PromoteChosenModifiersToCompatible(Level level)
  {
    // do not iterate multiple times
    bool any = false;
    foreach (IModifier modifier in GetModifiersForLevel(level))
    {
      any = true;
      _chosenModifiers.Remove(modifier);
      _compatibleModifiers.Add(modifier);
      _modifierToStrength[modifier] = GetModifierStrength(modifier);
    }
    return any;
  }

  /// <summary>
  /// Promotes compatible modifiers to preview modifiers.
  /// </summary>
  /// <returns>True if any modifiers were promoted to a preview modifier.</returns>
  protected internal virtual bool PromoteCompatibleModifiersToPreview()
  {
    // do not iterate multiple times
    bool any = false;
    foreach (IModifier modifier in _compatibleModifiers.ToList()) // copy because we modify the list
    {
      any = true;
      _compatibleModifiers.Remove(modifier);
      _previewModifiers.Add(modifier);
      modifier.Preview(_modifierToStrength[modifier]);
    }
    return any;
  }

  /// <summary>
  /// Promotes preview modifiers to active modifiers.
  /// </summary>
  /// <returns>True if any modifier was promoted to an active modifier.</returns>
  protected internal bool PromotePreviewModifiersToActive()
  {
    _activeModifiers = new List<IModifier>(_previewModifiers);
    _previewModifiers.Clear();

    // do not iterate multiple times
    bool any = false;
    foreach (IModifier modifier in _activeModifiers)
    {
      any = true;
      modifier.Active(_modifierToStrength[modifier]);
    }
    return any;
  }

  protected abstract float GetModifierStrength(IModifier modifier);

  private protected IEnumerable<IModifier> GetModifiersForLevel(Level level)
  {
    List<IModifier> modifiers = [];

    foreach (IModifier modifierToAdd in _chosenModifiers)
    {
      if (ModifierRegistry.Compatible(modifierToAdd, level, modifiers))
      {
        modifiers.Add(modifierToAdd);
      }
    }

    return modifiers;
  }

  internal IEnumerable<string> GetPreviewModifierNames()
  {
    return _previewModifiers.Select(modifier => modifier.GetLocalizedName());
  }

  internal bool IsTrapActive(string modifierUid) => _activeModifiers.Any(modifier => modifier.Uid == modifierUid);

  public void Dispose()
  {
    Plugin.Logger.LogInfo($"[{nameof(ModifierManagerBase)}] Disposing");
    ClearAllModifiers();
  }
}
