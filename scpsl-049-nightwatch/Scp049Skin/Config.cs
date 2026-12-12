namespace Scp049Skin
{
    public sealed class Config
    {
        public Config()
        {
            EnableForScp049 = true;
            StartWithHat = false;
        }

        public bool EnableForScp049 { get; set; }
        public bool StartWithHat { get; set; }
    }
}
