using System.IO;

namespace Accessibility
{
    public class HearthstoneAccessConstants
    {
        public static string HEARTHSTONE_VERSION = "25.0.0.158725";

        public static string HEARTHSTONE_ACCESS_VERSION = "46";

        public static bool DEV_MODE = false;

        public static bool DEBUG_SOUND = false;

        public static string GetGithubToken()
        {
            return DEV_MODE ? File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), "dev-github-token.txt")) : null;
        }

        private static string GetGithubGroupName()
        {
            return DEV_MODE ? File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), "dev-github-group.txt")) : "HearthstoneAccess";
        }

        public static string GetHearthstoneAccessRepoUrl()
        {
            var githubGroupName = GetGithubGroupName();

            return $"https://raw.githubusercontent.com/{githubGroupName}/HearthstoneAccess";
        }
    }
}
