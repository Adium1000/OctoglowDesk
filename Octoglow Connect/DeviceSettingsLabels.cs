namespace OctoglowSender;

// Shared wording for the same setting across Clock, Macro and Cloud.
internal static class DeviceSettingsLabels
{
    internal static string CustomTones => AppStrings.IsEnglish ? "Custom tones" : "Tonuri personalizate";
    internal static string NowPlaying => AppStrings.IsEnglish ? "Now Playing" : "Redare curentă";
    internal static string MiniVisualizer => AppStrings.IsEnglish ? "Mini visualizer" : "Mini-vizualizator";
    internal static string VisualizerStyle => AppStrings.IsEnglish ? "Visualizer style" : "Stil vizualizator";
    internal static string Sensitivity => AppStrings.IsEnglish ? "Sensitivity" : "Sensibilitate";
    internal static string AudioLevelsDescription => AppStrings.IsEnglish ? "Replace the icon with audio levels." : "Înlocuiește iconița cu nivelurile audio.";
    internal static string AudioSensitivityDescription => AppStrings.IsEnglish ? "Adjust how strongly the visualization responds." : "Reglează cât de puternic reacționează vizualizarea.";
}
