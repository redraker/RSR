using Dalamud.Interface.ManagedFontAtlas;
using ECommons.DalamudServices;
using ECommons.Logging;
using RebornMaterial;
using System.Collections;

namespace RotationSolver.UI;

/// <summary>
/// RebornMaterial draws headings and small text with the game's Axis font, which has no Hangul.
/// For Korean, this swaps those cached fonts for the Dalamud default font at the same size.
/// It relies on library internals; if they change, it logs once and leaves the fonts alone.
/// </summary>
internal static class KoreanFontFix
{
	private static readonly HashSet<IFontHandle> _ours = [];
	private static bool _failed;

	public static void Apply()
	{
		if (_failed || !MainWindow.KRLanguageClient)
		{
			return;
		}

		try
		{
			const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
			var cacheType = typeof(M3Fonts).GetNestedType("CachedFont", BindingFlags.Public | BindingFlags.NonPublic)
				?? throw new MissingMemberException("M3Fonts.CachedFont");
			var cache = typeof(M3Fonts).GetField("_handles", Any)?.GetValue(null) as IDictionary
				?? throw new MissingMemberException("M3Fonts._handles");
			var handleProperty = cacheType.GetProperty("Handle", Any)
				?? throw new MissingMemberException("CachedFont.Handle");
			var lastUsedProperty = cacheType.GetProperty("LastUsedFrame", Any)
				?? throw new MissingMemberException("CachedFont.LastUsedFrame");

			List<int> pending = [];
			foreach (DictionaryEntry entry in cache)
			{
				if (handleProperty.GetValue(entry.Value) is IFontHandle handle && !_ours.Contains(handle))
				{
					pending.Add((int)entry.Key);
				}
			}

			foreach (var size in pending)
			{
				var old = cache[size];
				var replacement = Svc.PluginInterface.UiBuilder.FontAtlas.NewDelegateFontHandle(
					e => e.OnPreBuild(toolkit => toolkit.AddDalamudDefaultFont(size)));
				var cached = Activator.CreateInstance(cacheType, Any, null, [replacement], null);
				lastUsedProperty.SetValue(cached, lastUsedProperty.GetValue(old));
				_ = _ours.Add(replacement);
				cache[size] = cached;
				(handleProperty.GetValue(old) as IFontHandle)?.Dispose();
			}
		}
		catch (Exception ex)
		{
			_failed = true;
			PluginLog.Warning($"Could not apply the Korean font fix: {ex}");
		}
	}
}
