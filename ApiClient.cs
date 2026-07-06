using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace StoreSystem.Desktop
{
    public static class ApiClient
    {
        private static HttpClient _http;

        /// <summary>Joriy server manzili (masalan http://192.168.1.2:5050/).</summary>
        public static string BaseUrl { get; private set; }

        static ApiClient()
        {
            BaseUrl = Normalize(ClientConfig.Load().ServerUrl);
            _http = Build(BaseUrl);
        }

        private static HttpClient Build(string baseUrl)
        {
            var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (_, _, _, _) => true
            };
            return new HttpClient(handler)
            {
                BaseAddress = new Uri(baseUrl),
                Timeout = TimeSpan.FromSeconds(20)
            };
        }

        /// <summary>Server manzilini almashtiradi va saqlaydi.</summary>
        public static void SetBaseUrl(string url)
        {
            BaseUrl = Normalize(url);
            _http = Build(BaseUrl);
        }

        public static string Normalize(string raw)
        {
            var s = (raw ?? "").Trim();
            if (s.Length == 0) return "http://localhost:5050/";

            if (!s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                s = "http://" + s;

            int schemeEnd = s.IndexOf("://", StringComparison.Ordinal) + 3;
            int slash = s.IndexOf('/', schemeEnd);
            string authority = slash >= 0 ? s.Substring(schemeEnd, slash - schemeEnd) : s.Substring(schemeEnd);
            string rest = slash >= 0 ? s.Substring(slash) : "";

            if (authority.Length > 0 && !authority.Contains(":"))
                authority += ":5050";

            s = s.Substring(0, schemeEnd) + authority + rest;
            if (!s.EndsWith("/")) s += "/";
            return s;
        }

        /// <summary>
        /// Server bilan aloqani tez tekshiradi. Ulanib bo'lmasa false qaytaradi (xato otmaydi).
        /// </summary>
        public static async Task<bool> PingAsync(string? url = null, int timeoutMs = 2500)
        {
            try
            {
                var baseUrl = url != null ? Normalize(url) : BaseUrl;
                var handler = new HttpClientHandler
                {
                    ServerCertificateCustomValidationCallback = (_, _, _, _) => true
                };
                using var http = new HttpClient(handler)
                {
                    BaseAddress = new Uri(baseUrl),
                    Timeout = TimeSpan.FromMilliseconds(timeoutMs)
                };

                try
                {
                    var res = await http.GetAsync("api/ping");
                    if (res.IsSuccessStatusCode) return true;
                }
                catch { }

                try
                {
                    var res2 = await http.GetAsync("api/Users");
                    if (res2.IsSuccessStatusCode) return true;
                }
                catch { }

                return false;
            }
            catch
            {
                return false;
            }
        }

        // Server javob bergani (holati qanday bo'lishidan qat'i nazar) = aloqa bor.
        private static void Reachable() { try { ConnectionManager.ReportSuccess(); } catch { } }
        // Serverga umuman ulanib bo'lmadi = aloqa yo'q.
        private static void Unreachable() { try { ConnectionManager.ReportFailure(); } catch { } }

        public static async Task<T?> GetAsync<T>(string url)
        {
            try
            {
                var res = await _http.GetAsync(url);
                Reachable();
                if (!res.IsSuccessStatusCode) return default;
                var json = await res.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<T>(json);
            }
            catch
            {
                Unreachable();
                return default;
            }
        }

        public static async Task<T?> PostAsync<T>(string url, object body)
        {
            try
            {
                var json = JsonConvert.SerializeObject(body);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var res = await _http.PostAsync(url, content);
                Reachable();
                if (!res.IsSuccessStatusCode) return default;
                var responseJson = await res.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<T>(responseJson);
            }
            catch
            {
                Unreachable();
                return default;
            }
        }

        public static async Task<bool> PostVoidAsync(string url, object? body = null)
        {
            try
            {
                var json = body != null ? JsonConvert.SerializeObject(body) : "{}";
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var res = await _http.PostAsync(url, content);
                Reachable();
                return res.IsSuccessStatusCode;
            }
            catch
            {
                Unreachable();
                return false;
            }
        }

        public static async Task<T?> PutAsync<T>(string url, object body)
        {
            try
            {
                var json = JsonConvert.SerializeObject(body);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var res = await _http.PutAsync(url, content);
                Reachable();
                if (!res.IsSuccessStatusCode) return default;
                var responseJson = await res.Content.ReadAsStringAsync();
                return JsonConvert.DeserializeObject<T>(responseJson);
            }
            catch
            {
                Unreachable();
                return default;
            }
        }

        // PUT qilib, natijani batafsil qaytaradi (ok + HTTP status). Ulanib
        // bo'lmasa status = -1.
        public static async Task<(bool ok, int status, string body)> PutDetailedAsync(string url, object? body = null)
        {
            try
            {
                var json = body != null ? JsonConvert.SerializeObject(body) : "{}";
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var res = await _http.PutAsync(url, content);
                Reachable();
                var responseBody = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, (int)res.StatusCode, responseBody);
            }
            catch (Exception ex)
            {
                Unreachable();
                return (false, -1, ex.Message);
            }
        }

        // GET qilib, ham natija obyektini, ham holatni qaytaradi.
        public static async Task<(bool ok, int status, T? value)> GetDetailedAsync<T>(string url)
        {
            try
            {
                var res = await _http.GetAsync(url);
                Reachable();
                if (!res.IsSuccessStatusCode) return (false, (int)res.StatusCode, default);
                var json = await res.Content.ReadAsStringAsync();
                return (true, (int)res.StatusCode, JsonConvert.DeserializeObject<T>(json));
            }
            catch
            {
                Unreachable();
                return (false, -1, default);
            }
        }

        public static async Task<bool> DeleteAsync(string url)
        {
            try
            {
                var res = await _http.DeleteAsync(url);
                Reachable();
                return res.IsSuccessStatusCode;
            }
            catch
            {
                Unreachable();
                return false;
            }
        }

        public static async Task<string> PostRawAsync(string url, object body)
        {
            try
            {
                var json = JsonConvert.SerializeObject(body);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var res = await _http.PostAsync(url, content);
                Reachable();
                return await res.Content.ReadAsStringAsync();
            }
            catch
            {
                Unreachable();
                return "";
            }
        }

        // POST qilib, natijani batafsil qaytaradi: muvaffaqiyat, HTTP status va javob matni.
        public static async Task<(bool ok, int status, string body)> PostDetailedAsync(string url, object? body = null)
        {
            try
            {
                var json = body != null ? JsonConvert.SerializeObject(body) : "{}";
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var res = await _http.PostAsync(url, content);
                Reachable();
                var responseBody = await res.Content.ReadAsStringAsync();
                return (res.IsSuccessStatusCode, (int)res.StatusCode, responseBody);
            }
            catch (Exception ex)
            {
                Unreachable();
                return (false, -1, ex.Message);
            }
        }

        // ───────────────────────────────────────────────────────────
        //  ZAXIRA (BACKUP) uchun: fayl yuklab olish / yuklash
        // ───────────────────────────────────────────────────────────

        /// <summary>Serverdan baytlar (masalan zaxira fayli) ni yuklab oladi.</summary>
        public static async Task<byte[]?> DownloadBytesAsync(string url)
        {
            try
            {
                using var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(5));
                var res = await _http.GetAsync(url, cts.Token);
                Reachable();
                if (!res.IsSuccessStatusCode) return null;
                return await res.Content.ReadAsByteArrayAsync(cts.Token);
            }
            catch
            {
                Unreachable();
                return null;
            }
        }

        /// <summary>Faylni serverga (multipart/form-data) yuklaydi. Natija: muvaffaqiyat + javob matni.</summary>
        public static async Task<(bool ok, string body)> UploadFileAsync(string url, string fileName, byte[] data)
        {
            try
            {
                using var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(5));
                using var content = new MultipartFormDataContent();
                var fileContent = new ByteArrayContent(data);
                fileContent.Headers.ContentType =
                    new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
                content.Add(fileContent, "file", fileName);

                var res = await _http.PostAsync(url, content, cts.Token);
                Reachable();
                var body = await res.Content.ReadAsStringAsync(cts.Token);
                return (res.IsSuccessStatusCode, body);
            }
            catch (Exception ex)
            {
                Unreachable();
                return (false, ex.Message);
            }
        }
    }
}
