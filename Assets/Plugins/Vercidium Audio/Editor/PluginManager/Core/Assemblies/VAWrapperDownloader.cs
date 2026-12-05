using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine.Networking;

namespace VAudioUnity.Editor.PluginManager.Core
{
    internal static class VAWrapperDownloader
    {
        private const string Owner = "vercidium-audio";
        public const string Repository = "vaudio-native-wrapper";
        private const string ApiRoot = "https://api.github.com/repos/" + Owner;
        private const string CodeloadRoot = "https://codeload.github.com/" + Owner;
        private const int PerPage = 100;

        public static readonly Version SupportedSdkMinorVersion = new(1, 11);
        private static readonly Regex MajorPattern = new(@"#define\s+VA_VERSION_MAJOR\s+(\d+)", RegexOptions.Compiled);
        private static readonly Regex MinorPattern = new(@"#define\s+VA_VERSION_MINOR\s+(\d+)", RegexOptions.Compiled);
        private static readonly Regex PatchPattern = new(@"#define\s+VA_VERSION_PATCH\s+(\d+)", RegexOptions.Compiled);
        private static readonly Regex BranchVersionPattern = new(@"(\d+)\.(\d+)\.(\d+)", RegexOptions.Compiled);
        private static readonly Regex NextLinkPattern = new("<([^>]+)>;\\s*rel=\"next\"", RegexOptions.Compiled);


        public static bool TryParseVersionFromHeader(string headerPath, out Version version)
        {
            version = null;
            if (string.IsNullOrEmpty(headerPath) || !File.Exists(headerPath)) return false;

            var content = File.ReadAllText(headerPath);
            var major = MajorPattern.Match(content);
            var minor = MinorPattern.Match(content);
            var patch = PatchPattern.Match(content);
            if (!major.Success || !minor.Success || !patch.Success) return false;

            version = new Version(int.Parse(major.Groups[1].Value), int.Parse(minor.Groups[1].Value),
                int.Parse(patch.Groups[1].Value));
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsSdkVersionSupported(Version version)
        {
            return version != null && version.Major == SupportedSdkMinorVersion.Major &&
                   version.Minor == SupportedSdkMinorVersion.Minor;
        }

        public static string ResolveBestBranch(IEnumerable<string> branchNames, Version sdkVersion)
        {
            if (branchNames == null || !IsSdkVersionSupported(sdkVersion)) return null;
            var versions = branchNames.Select(name => (name, match: BranchVersionPattern.Match(name)))
                .Where(item => item.match.Success).Select(item => (item.name,
                    version: new Version(int.Parse(item.match.Groups[1].Value), int.Parse(item.match.Groups[2].Value),
                        int.Parse(item.match.Groups[3].Value)))).ToList();

            return versions.FirstOrDefault(item => item.version == sdkVersion).name ?? versions
                .Where(item => item.version <= sdkVersion).OrderByDescending(item => item.version)
                .Select(item => item.name).FirstOrDefault();
        }

        public static async Task<List<string>> GetAllBranchesAsync(string repo)
        {
            var branchNames = new List<string>();
            var url = $"{ApiRoot}/{repo}/branches?per_page={PerPage}";

            while (!string.IsNullOrEmpty(url))
            {
                using var request = UnityWebRequest.Get(url);
                request.SetRequestHeader("Accept", "application/vnd.github+json");

                var token = VASecureSettings.GitHubPersonalAccessToken;
                if (!string.IsNullOrEmpty(token)) request.SetRequestHeader("Authorization", $"Bearer {token}");

                await SendAsync(request);

                if (request.result != UnityWebRequest.Result.Success)
                    throw new InvalidOperationException(
                        $"Failed to list branches for {Owner}/{repo}: {request.error} ({request.responseCode})");

                var page = ParseBranchNames(request.downloadHandler.text);
                branchNames.AddRange(page);

                url = ExtractNextLink(request.GetResponseHeader("Link"));
            }

            return branchNames;
        }

        public static async Task<byte[]> DownloadBranchZipAsync(string repo, string branchName)
        {
            var url = $"{CodeloadRoot}/{repo}/zip/refs/heads/{Uri.EscapeDataString(branchName)}";

            using var request = UnityWebRequest.Get(url);
            await SendAsync(request);

            return request.result != UnityWebRequest.Result.Success
                ? throw new InvalidOperationException(
                    $"Failed to download {Owner}/{repo}@{branchName}: {request.error} ({request.responseCode})")
                : request.downloadHandler.data;
        }

        private static List<string> ParseBranchNames(string json)
        {
            var names = new List<string>();
            foreach (Match match in Regex.Matches(json, "\"name\"\\s*:\\s*\"([^\"]+)\""))
                names.Add(match.Groups[1].Value);
            return names;
        }

        private static string ExtractNextLink(string linkHeader)
        {
            if (string.IsNullOrEmpty(linkHeader)) return null;
            var match = NextLinkPattern.Match(linkHeader);
            return match.Success ? match.Groups[1].Value : null;
        }

        private static Task SendAsync(UnityWebRequest request)
        {
            var tcs = new TaskCompletionSource<bool>();
            var operation = request.SendWebRequest();
            operation.completed += _ => tcs.SetResult(true);
            return tcs.Task;
        }
    }
}