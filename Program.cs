using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace IpAnalyzer
{
    public class Program
    {
        private static readonly HttpClient _httpClient = new HttpClient();
        private static readonly string _cacheFilePath = "ip_cache.json";
        private static readonly string _logFilePath = "ip_analyzer.log";
        private static readonly ConcurrentDictionary<string, IpData> _cache = new ConcurrentDictionary<string, IpData>();
        private static readonly SemaphoreSlim _throttler = new SemaphoreSlim(3, 3);
        private static readonly object _logLock = new object();

        public static async Task Main(string[] args)
        {
            try
            {
                Log("=== IP Address Analyzer Started ===");

                await LoadCacheAsync();

                Console.WriteLine("=== IP Address Analyzer ===\n");

                var ipAddresses = await LoadIpAddressesAsync("IPs.txt");
                Console.WriteLine($"Loaded {ipAddresses.Length} IP addresses from file.\n");
                Log($"Loaded {ipAddresses.Length} IP addresses from file.");

                var ipDataList = new ConcurrentBag<IpData>();
                var tasks = new List<Task>();

                foreach (var ip in ipAddresses)
                {
                    await _throttler.WaitAsync();
                    
                    tasks.Add(Task.Run(async () =>
                    {
                        try
                        {
                            await ProcessIpAddressAsync(ip, ipDataList);
                        }
                        finally
                        {
                            _throttler.Release();
                        }
                    }));
                }

                await Task.WhenAll(tasks);

                await SaveCacheAsync();

                AnalyzeAndDisplayResults(ipDataList.ToList());

                await ExportResultsAsync(ipDataList.ToList());

                Log("=== Program completed successfully ===");
                Console.WriteLine("\nProgram completed successfully!");
                Console.WriteLine($"Results exported to: results.json, results.csv");
                Console.WriteLine($"Log file: {_logFilePath}");
                Console.WriteLine($"Cache file: {_cacheFilePath}");
            }
            catch (Exception ex)
            {
                Log($"Fatal error: {ex.Message}\n{ex.StackTrace}", isError: true);
                Console.WriteLine($"Error: {ex.Message}");
            }
        }

        private static async Task<string[]> LoadIpAddressesAsync(string filePath)
        {
            if (!File.Exists(filePath))
            {
                Log($"File {filePath} not found. Using default IP list.", isWarning: true);
                Console.WriteLine($"Warning: File {filePath} not found. Using default IP list.");
                return GetDefaultIpAddresses();
            }

            try
            {
                var lines = await File.ReadAllLinesAsync(filePath);
                return lines.Where(line => !string.IsNullOrWhiteSpace(line))
                            .Select(line => line.Trim())
                            .ToArray();
            }
            catch (Exception ex)
            {
                Log($"Error reading file {filePath}: {ex.Message}", isError: true);
                throw;
            }
        }

        private static string[] GetDefaultIpAddresses()
        {
            return new[]
            {
                "5.18.233.41",
                "46.147.120.9",
                "91.203.56.188",
                "89.163.214.77",
                "138.201.95.12",
                "54.182.91.203",
                "51.158.102.66",
                "133.242.187.19",
                "3.120.54.98",
                "177.72.34.90",
                "203.12.89.45"
            };
        }

        private static async Task ProcessIpAddressAsync(string ip, ConcurrentBag<IpData> ipDataList)
        {
            try
            {
                if (!IPAddress.TryParse(ip, out _))
                {
                    Log($"Invalid IP address: {ip}", isWarning: true);
                    Console.WriteLine($"✗ Invalid IP: {ip}");
                    return;
                }

                if (_cache.TryGetValue(ip, out var cachedData))
                {
                    ipDataList.Add(cachedData);
                    Log($"Cache hit for {ip}");
                    Console.WriteLine($"✓ From cache: {ip} ({cachedData.Country}, {cachedData.City})");
                    return;
                }

                var ipData = await GetIpDataWithRetryAsync(ip);
                if (ipData != null)
                {
                    _cache.TryAdd(ip, ipData);
                    ipDataList.Add(ipData);
                    Console.WriteLine($"✓ Processed: {ip} ({ipData.Country}, {ipData.City})");
                }
            }
            catch (Exception ex)
            {
                Log($"Error processing {ip}: {ex.Message}", isError: true);
                Console.WriteLine($"✗ Error processing {ip}: {ex.Message}");
            }
        }

        private static async Task<IpData> GetIpDataWithRetryAsync(string ip, int maxRetries = 3)
        {
            int retryCount = 0;
            
            while (retryCount < maxRetries)
            {
                try
                {
                    return await GetIpDataAsync(ip);
                }
                catch (HttpRequestException httpEx) when (retryCount < maxRetries - 1)
                {
                    retryCount++;
                    int delay = 1000 * retryCount;
                    Log($"Retry {retryCount}/{maxRetries} for {ip} after {delay}ms. Error: {httpEx.Message}", isWarning: true);
                    await Task.Delay(delay);
                }
                catch (Exception ex)
                {
                    Log($"Non-retryable error for {ip}: {ex.Message}", isError: true);
                    throw;
                }
            }

            Log($"Failed to get data for {ip} after {maxRetries} retries", isError: true);
            return null;
        }

        private static async Task<IpData> GetIpDataAsync(string ip)
        {
            try
            {
                var url = $"https://ipinfo.io/{ip}/json";
                
                await Task.Delay(1000); 
                
                var response = await _httpClient.GetStringAsync(url);
                var data = JsonConvert.DeserializeObject<IpData>(response);
                
                if (data != null)
                {
                    data.OriginalIp = ip;
                    data.FetchedAt = DateTime.UtcNow;
                }
                
                Log($"API success for {ip}: {data?.Country}, {data?.City}");
                return data;
            }
            catch (HttpRequestException httpEx)
            {
                Log($"API error for {ip}: HTTP {httpEx.StatusCode} - {httpEx.Message}", isError: true);
                throw;
            }
            catch (Exception ex)
            {
                Log($"Unexpected error for {ip}: {ex.Message}", isError: true);
                throw;
            }
        }

        private static void AnalyzeAndDisplayResults(List<IpData> ipDataList)
        {
            if (ipDataList == null || !ipDataList.Any())
            {
                Console.WriteLine("No IP data available for analysis.");
                Log("No IP data available for analysis.", isWarning: true);
                return;
            }

            var countryGroups = ipDataList
                .Where(d => !string.IsNullOrEmpty(d?.Country))
                .GroupBy(d => d.Country.ToUpper())
                .Select(g => new CountryInfo
                {
                    CountryCode = g.Key,
                    Count = g.Count(),
                    Cities = g.Where(x => !string.IsNullOrEmpty(x?.City))
                             .Select(x => x.City)
                             .Distinct(StringComparer.OrdinalIgnoreCase)
                             .OrderBy(c => c)
                             .ToList(),
                    Ips = g.Select(x => x.OriginalIp).Where(ip => !string.IsNullOrEmpty(ip)).ToList()
                })
                .OrderByDescending(g => g.Count)
                .ToList();

            Console.WriteLine("\n=== COUNTRY STATISTICS ===");
            Console.WriteLine("=========================");
            var countryStats = string.Join("; ", countryGroups.Select(c => $"{c.CountryCode} - {c.Count}"));
            Console.WriteLine(countryStats);

            if (countryGroups.Any())
            {
                var topCountry = countryGroups.First();
                Console.WriteLine($"\n=== TOP COUNTRY: {topCountry.CountryCode} ===");
                Console.WriteLine($"Total IPs: {topCountry.Count}");
                
                if (topCountry.Cities != null && topCountry.Cities.Any())
                {
                    Console.WriteLine("\nCities:");
                    foreach (var city in topCountry.Cities)
                    {
                        var cityIps = ipDataList
                            .Where(d => d?.Country?.ToUpper() == topCountry.CountryCode && 
                                        d?.City?.Equals(city, StringComparison.OrdinalIgnoreCase) == true)
                            .Select(d => d.OriginalIp)
                            .Where(ip => !string.IsNullOrEmpty(ip))
                            .ToList();
                        
                        Console.WriteLine($"  • {city} ({cityIps.Count} IPs): {string.Join(", ", cityIps)}");
                    }
                }

                Console.WriteLine($"\nAll IPs for {topCountry.CountryCode}:");
                if (topCountry.Ips != null && topCountry.Ips.Any())
                {
                    Console.WriteLine(string.Join(", ", topCountry.Ips.OrderBy(ip => ip)));
                }
            }

            Log($"Analysis complete. Total IPs: {ipDataList.Count}, Countries: {countryGroups.Count}");
        }

        private static async Task ExportResultsAsync(List<IpData> ipDataList)
        {
            try
            {
                var json = JsonConvert.SerializeObject(new
                {
                    AnalysisDate = DateTime.UtcNow,
                    TotalIps = ipDataList.Count,
                    Countries = ipDataList
                        .Where(d => !string.IsNullOrEmpty(d?.Country))
                        .GroupBy(d => d.Country)
                        .Select(g => new
                        {
                            Country = g.Key,
                            Count = g.Count(),
                            Cities = g.Where(x => !string.IsNullOrEmpty(x.City))
                                     .Select(x => x.City)
                                     .Distinct()
                                     .ToList()
                        })
                        .OrderByDescending(x => x.Count)
                        .ToList(),
                    IpDetails = ipDataList.OrderBy(x => x.OriginalIp)
                }, Formatting.Indented);

                await File.WriteAllTextAsync("results.json", json);
                Log("Results exported to results.json");

                var csv = new StringBuilder();
                csv.AppendLine("IP,Country,City,Region,Organization,Hostname,LatLong,Postal,Timezone,FetchedAt");
                
                foreach (var data in ipDataList.OrderBy(x => x.OriginalIp))
                {
                    csv.AppendLine($"\"{data.OriginalIp}\"," +
                                   $"\"{data.Country ?? ""}\"," +
                                   $"\"{data.City ?? ""}\"," +
                                   $"\"{data.Region ?? ""}\"," +
                                   $"\"{data.Organization ?? ""}\"," +
                                   $"\"{data.Hostname ?? ""}\"," +
                                   $"\"{data.Location ?? ""}\"," +
                                   $"\"{data.Postal ?? ""}\"," +
                                   $"\"{data.Timezone ?? ""}\"," +
                                   $"\"{data.FetchedAt:yyyy-MM-dd HH:mm:ss}\"");
                }

                await File.WriteAllTextAsync("results.csv", csv.ToString());
                Log("Results exported to results.csv");
            }
            catch (Exception ex)
            {
                Log($"Error exporting results: {ex.Message}", isError: true);
                Console.WriteLine($"Warning: Could not export results: {ex.Message}");
            }
        }

        private static async Task LoadCacheAsync()
        {
            try
            {
                if (File.Exists(_cacheFilePath))
                {
                    var json = await File.ReadAllTextAsync(_cacheFilePath);
                    var cacheData = JsonConvert.DeserializeObject<Dictionary<string, IpData>>(json);
                    
                    if (cacheData != null)
                    {
                        foreach (var kvp in cacheData)
                        {
                            _cache.TryAdd(kvp.Key, kvp.Value);
                        }
                        Log($"Cache loaded from {_cacheFilePath}: {_cache.Count} entries");
                    }
                }
                else
                {
                    await Task.CompletedTask;
                }
            }
            catch (Exception ex)
            {
                Log($"Error loading cache: {ex.Message}", isWarning: true);
            }
        }

        private static async Task SaveCacheAsync()
        {
            try
            {
                var json = JsonConvert.SerializeObject(_cache.ToDictionary(kvp => kvp.Key, kvp => kvp.Value), Formatting.Indented);
                await File.WriteAllTextAsync(_cacheFilePath, json);
                Log($"Cache saved to {_cacheFilePath}: {_cache.Count} entries");
            }
            catch (Exception ex)
            {
                Log($"Error saving cache: {ex.Message}", isWarning: true);
            }
        }

        private static void Log(string message, bool isError = false, bool isWarning = false)
        {
            try
            {
                var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                var logLevel = isError ? "ERROR" : (isWarning ? "WARN" : "INFO");
                var logMessage = $"{timestamp} [{logLevel}] {message}";
                
                lock (_logLock)
                {
                    File.AppendAllText(_logFilePath, logMessage + Environment.NewLine);
                }

                if (isError)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"[ERROR] {message}");
                    Console.ResetColor();
                }
                else if (isWarning)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine($"[WARN] {message}");
                    Console.ResetColor();
                }
            }
            catch
            {
            }
        }
    }

    public class IpData
    {
        [JsonProperty("ip")]
        public string Ip { get; set; }
        [JsonProperty("country")]
        public string Country { get; set; }
        [JsonProperty("city")]
        public string City { get; set; }
        [JsonProperty("region")]
        public string Region { get; set; }
        [JsonProperty("org")]
        public string Organization { get; set; }
        [JsonProperty("hostname")]
        public string Hostname { get; set; }
        [JsonProperty("loc")]
        public string Location { get; set; }
        [JsonProperty("postal")]
        public string Postal { get; set; }
        [JsonProperty("timezone")]
        public string Timezone { get; set; }
        public string OriginalIp { get; set; }
        public DateTime FetchedAt { get; set; }
    }

    public class CountryInfo
    {
        public string CountryCode { get; set; }
        public int Count { get; set; }
        public List<string> Cities { get; set; }
        public List<string> Ips { get; set; }
    }
}