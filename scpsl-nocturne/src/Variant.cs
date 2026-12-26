namespace Nocturne
{
    // Build two independent assemblies. Only LabAPI types cross the optional
    // handoff, so neither assembly needs to be resolved to load the other.
    internal static class Variant
    {
#if VESPER
        public const string Name="Vesper", Peer="Nocturne", Command="vesper", Alias="nv2",
            Title="VX-04 菱镜", Description="菱形四筒夜视仪 · 佩戴、夜视和收镜";
        public const int KeyId=742072;
        public const string White="E6F4FF", Luminous="8FF8FF", Mint="7CE3FF", Field="44B3E6",
            Sweep="ACF6FF", Ink="051326", Vignette="090F22", Icon="◆◆ ◆◆   VX / 04  <size=60%>菱镜夜视仪</size>",
            Face="◆", Edge="B9B4EE", Rim="70718A", Cap="292C38", Trim="858499", Status="77FFDF",
            Glass="9B94C8", Lens="CDC6F4", End="菱镜已收起";
#else
        public const string Name="Nocturne", Peer="Vesper", Command="nv", Alias="nocturne",
            Title="PN-04 全景", Description="四筒全景夜视仪 · 佩戴、夜视和收镜";
        public const int KeyId=742071;
        public const string White="E1FFEC", Luminous="B5FFD1", Mint="69EEA3", Field="05DE84",
            Sweep="A6FFBB", Ink="02150E", Vignette="00160E", Icon="◉◉ ◉◉   PN / 04  <size=60%>四筒全景夜视仪</size>",
            Face="●", Edge="BDE6FD", Rim="4F5358", Cap="675940", Trim="C4AA82", Status="F6AD51",
            Glass="21777F", Lens="0A1D37", End="夜视仪已收起";
#endif
    }
}
