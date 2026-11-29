namespace RhythmDoctor.Archipelago.Patches;

/// <summary>
/// Append our plugin's version to Rhythm Doctor's version on the home screen.
/// </summary>
[HarmonyPatch(typeof(RDVersionText))]
internal static class VersionTextPatch
{
  [HarmonyPatch(nameof(RDVersionText.SetPage))]
  [HarmonyPostfix]
  private static void AppendClientVersionPatch(RDVersionText __instance)
  {
    string text = __instance.text.text +=
      " / Archipelago v"
      + MyPluginInfo.PLUGIN_VERSION
      + (string.IsNullOrEmpty(Plugin.SUBVERSION) ? "" : '-' + Plugin.SUBVERSION);

#if DEBUG
    text += "D";
#endif

    __instance.text.text = text;
  }
}
