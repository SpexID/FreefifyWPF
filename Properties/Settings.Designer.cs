namespace Freefify.Properties
{
    internal sealed partial class Settings : System.Configuration.ApplicationSettingsBase
    {
        private static Settings defaultInstance =
            ((Settings)(System.Configuration.ApplicationSettingsBase.Synchronized(new Settings())));

        public static Settings Default => defaultInstance;

        [System.Configuration.UserScopedSetting()]
        [System.Configuration.DefaultSettingValue("")]
        public string MusicFolder
        {
            get => ((string)(this["MusicFolder"]));
            set => this["MusicFolder"] = value;
        }
    }
}