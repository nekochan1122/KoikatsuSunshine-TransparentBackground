using System;

namespace KKS_TransparentBackground
{
    public sealed class ConfigurationManagerAttributes
    {
        public bool? ShowRangeAsPercent;
        public Action<object> CustomDrawer;
        public bool? Browsable;
        public string Category;
        public object DefaultValue;
        public bool? HideDefaultButton;
        public bool? HideSettingName;
        public string Description;
        public string DispName;
        public int? Order;
        public bool? ReadOnly;
        public bool? IsAdvanced;
    }
}
