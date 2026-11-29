using System;

namespace H1Emu_Launcher.Classes
{
    class Info
    {
        public static string APPLICATION_DATA_PATH = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        public static string ASSET_PACK_FEED = "https://raw.githubusercontent.com/H1emu/asset-pack/refs/heads/main/feed.json";

        public static string GAME_CRASH_URL = "https://www.h1emu.com/game-error?code=G";
    }
}
