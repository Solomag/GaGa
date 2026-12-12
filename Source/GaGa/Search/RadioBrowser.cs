
// GaGa.
// A minimal radio player for the Windows Tray.


using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;


namespace GaGa.Search
{
    // fields filled in by DataContractJsonSerializer:
#pragma warning disable 0649

    /// <summary>
    /// A station from the radio-browser.info directory.
    /// Only the fields GaGa uses; missing fields are left empty.
    /// </summary>
    [DataContract]
    internal class RadioStation
    {
        [DataMember(Name = "stationuuid")] public String Uuid;
        [DataMember(Name = "name")] public String Name;
        [DataMember(Name = "url")] public String Url;
        [DataMember(Name = "url_resolved")] public String UrlResolved;
        [DataMember(Name = "homepage")] public String Homepage;
        [DataMember(Name = "country")] public String Country;
        [DataMember(Name = "countrycode")] public String CountryCode;
        [DataMember(Name = "tags")] public String Tags;
        [DataMember(Name = "codec")] public String Codec;
        [DataMember(Name = "bitrate")] public Int32 Bitrate;
        [DataMember(Name = "hls")] public Int32 Hls;
        [DataMember(Name = "votes")] public Int32 Votes;
        [DataMember(Name = "clickcount")] public Int32 ClickCount;

        /// <summary>
        /// The address to play: the resolved one (playlists already
        /// followed by the directory) when known, the original otherwise.
        /// </summary>
        public Uri StreamUri
        {
            get
            {
                Uri uri;
                foreach (String candidate in new String[] { UrlResolved, Url })
                {
                    if (!String.IsNullOrEmpty(candidate)
                        && Uri.TryCreate(candidate.Trim(), UriKind.Absolute, out uri)
                        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                        return uri;
                }
                return null;
            }
        }

        /// <summary>
        /// "MP3 128k", "AAC+ 64k", "FLAC"...
        /// </summary>
        public String Format
        {
            get
            {
                String codec = Codec;
                Boolean unknown = String.IsNullOrEmpty(codec) || codec.Equals("UNKNOWN", StringComparison.OrdinalIgnoreCase);

                if (unknown)
                {
                    Uri uri = StreamUri;
                    Boolean hls = Hls == 1 || (uri != null && uri.AbsolutePath.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase));
                    codec = hls ? "HLS" : "";
                }

                return (Bitrate > 0) ? (codec + " " + Bitrate + "k").Trim() : codec;
            }
        }
    }

    /// <summary>
    /// Minimal client for the radio-browser.info API (https://api.radio-browser.info),
    /// a free, community-maintained directory of internet radio stations.
    /// </summary>
    internal static class RadioBrowser
    {
        // the directory asks clients for a descriptive user agent:
        private const String UserAgent = "GaGa/2026 (Windows tray radio player; https://github.com/Solomag/GaGa)";

        // used when the server list can't be fetched:
        private static readonly String[] FallbackServers = {
            "de1.api.radio-browser.info",
            "de2.api.radio-browser.info",
            "fi1.api.radio-browser.info",
        };

        static RadioBrowser()
        {
            // the API is https-only and needs TLS 1.2 (3072), see HttpsRelay:
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType) 3072 | (SecurityProtocolType) 768;
            }
            catch (NotSupportedException)
            {
            }
        }

        private static readonly Object serversLock = new Object();
        private static List<String> servers;
        private static Int32 nextServer;

        [DataContract]
        private class ServerInfo
        {
            [DataMember(Name = "name")] public String Name;
        }

        private static T GetJson<T>(Uri uri, Int32 timeout)
        {
            HttpWebRequest request = (HttpWebRequest) WebRequest.Create(uri);
            request.UserAgent = UserAgent;
            request.Accept = "application/json";
            request.Timeout = timeout;
            request.ReadWriteTimeout = timeout;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

            using (WebResponse response = request.GetResponse())
            using (Stream stream = response.GetResponseStream())
            {
                DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
                return (T) serializer.ReadObject(stream);
            }
        }

        /// <summary>
        /// The directory runs on several mirrors; ask which ones exist (once)
        /// and spread requests across them.
        /// </summary>
        private static List<String> Servers()
        {
            lock (serversLock)
            {
                if (servers != null)
                    return servers;
            }

            List<String> found = new List<String>();
            try
            {
                List<ServerInfo> list = GetJson<List<ServerInfo>>(new Uri("https://all.api.radio-browser.info/json/servers"), 10000);
                foreach (ServerInfo info in list)
                {
                    if (!String.IsNullOrEmpty(info.Name) && !found.Contains(info.Name))
                        found.Add(info.Name);
                }
            }
            catch (Exception)
            {
                // fall back to the well-known mirrors below
            }

            if (found.Count == 0)
                found.AddRange(FallbackServers);

            lock (serversLock)
            {
                if (servers == null)
                {
                    servers = found;
                    nextServer = new Random().Next(found.Count);
                }
                return servers;
            }
        }

        private static String NextServer()
        {
            List<String> list = Servers();
            lock (serversLock)
            {
                String server = list[nextServer % list.Count];
                nextServer++;
                return server;
            }
        }

        /// <summary>
        /// The most stations one search returns: by name, or browsing.
        /// </summary>
        public const Int32 NameLimit = 500;
        public const Int32 BrowseLimit = 10000;

        /// <summary>
        /// Search by any mix of name (part of it), country (two-letter code)
        /// and genre (a tag, exactly). Empty ones are left out.
        /// Most popular first, up to NameLimit / BrowseLimit. Blocking: call from a background thread.
        /// </summary>
        public static List<RadioStation> Search(String name, String countryCode, String tag)
        {
            // browsing a whole country (or genre) lists all of it, as before;
            // a name (asked again at each typing pause) the most popular ones:
            Int32 limit = String.IsNullOrEmpty(name) ? BrowseLimit : NameLimit;
            String query = "/json/stations/search?hidebroken=true&order=clickcount&reverse=true&limit=" + limit;
            if (!String.IsNullOrEmpty(name))
                query += "&name=" + Uri.EscapeDataString(name.Trim());
            if (!String.IsNullOrEmpty(countryCode))
                query += "&countrycode=" + Uri.EscapeDataString(countryCode);
            if (!String.IsNullOrEmpty(tag))
                query += "&tag=" + Uri.EscapeDataString(tag) + "&tagExact=true";

            return Playable(WithMirrors(server => GetJson<List<RadioStation>>(new Uri("https://" + server + query), 20000)));
        }

        [DataContract]
        internal class Tag
        {
            [DataMember(Name = "name")] public String Name;
            [DataMember(Name = "stationcount")] public Int32 StationCount;

            public override String ToString()
            {
                return Name;
            }
        }

        private static List<Tag> tags;

        /// <summary>
        /// The most used genres (tags), by name (asked once per run).
        /// Blocking: call from a background thread.
        /// </summary>
        public static List<Tag> Tags()
        {
            List<Tag> cached = tags;
            if (cached != null)
                return cached;

            List<Tag> list = WithMirrors(server => GetJson<List<Tag>>(
                new Uri("https://" + server + "/json/tags?hidebroken=true&order=stationcount&reverse=true&limit=300"), 20000));

            List<Tag> result = new List<Tag>();
            foreach (Tag tag in list)
            {
                if (!String.IsNullOrEmpty(tag.Name) && tag.Name.Trim().Length > 1 && tag.StationCount > 0)
                    result.Add(tag);
            }

            result.Sort((a, b) => String.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            tags = result;
            return result;
        }

        [DataContract]
        internal class Country
        {
            [DataMember(Name = "name")] public String Name;
            [DataMember(Name = "iso_3166_1")] public String Code;
            [DataMember(Name = "stationcount")] public Int32 StationCount;

            public override String ToString()
            {
                return Name + "  (" + StationCount + ")";
            }
        }

        private static List<Country> countries;

        /// <summary>
        /// Countries that have stations, by name (asked once per run).
        /// Blocking: call from a background thread.
        /// </summary>
        public static List<Country> Countries()
        {
            List<Country> cached = countries;
            if (cached != null)
                return cached;

            List<Country> list = WithMirrors(server => GetJson<List<Country>>(
                new Uri("https://" + server + "/json/countries?hidebroken=true&order=name"), 20000));

            List<Country> result = new List<Country>();
            foreach (Country country in list)
            {
                if (country.StationCount > 0 && !String.IsNullOrEmpty(country.Name)
                    && !String.IsNullOrEmpty(country.Code) && country.Code.Length == 2)
                    result.Add(country);
            }

            result.Sort((a, b) => String.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            countries = result;
            return result;
        }

        /// <summary>
        /// A few random stations of the whole directory.
        /// Blocking: call from a background thread.
        /// </summary>
        public static List<RadioStation> Random(Int32 count)
        {
            // the mirrors cache answers by address: a fresh one each time
            String query = "/json/stations/search?hidebroken=true&order=random&limit=" + count
                + "&nocache=" + Guid.NewGuid().ToString("N");
            return Playable(WithMirrors(server => GetJson<List<RadioStation>>(new Uri("https://" + server + query), 20000)));
        }

        /// <summary>
        /// Ask one mirror, then others when it fails.
        /// </summary>
        private static T WithMirrors<T>(Func<String, T> ask)
        {
            Exception lastError = null;
            for (Int32 attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    return ask(NextServer());
                }
                catch (Exception e)
                {
                    lastError = e;
                }
            }
            throw lastError;
        }

        /// <summary>
        /// Leave out what can't be played or has no name.
        /// </summary>
        private static List<RadioStation> Playable(List<RadioStation> stations)
        {
            List<RadioStation> playable = new List<RadioStation>();
            foreach (RadioStation station in stations)
            {
                if (station.StreamUri != null && !String.IsNullOrEmpty(station.Name))
                {
                    station.Name = station.Name.Trim();
                    playable.Add(station);
                }
            }
            return playable;
        }

        /// <summary>
        /// Tell the directory that a station was played: this is how it ranks
        /// stations by popularity. Fire and forget, errors are ignored.
        /// </summary>
        public static void CountClick(String uuid)
        {
            if (String.IsNullOrEmpty(uuid))
                return;

            ThreadPool.QueueUserWorkItem(state =>
            {
                try
                {
                    Uri uri = new Uri("https://" + NextServer() + "/json/url/" + Uri.EscapeDataString(uuid));
                    HttpWebRequest request = (HttpWebRequest) WebRequest.Create(uri);
                    request.UserAgent = UserAgent;
                    request.Timeout = 10000;
                    using (request.GetResponse())
                    {
                    }
                }
                catch (Exception)
                {
                }
            });
        }
    }
#pragma warning restore 0649
}
