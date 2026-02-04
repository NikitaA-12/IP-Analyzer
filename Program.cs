using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace IpAnalyzer
{
    public class Program
    {
        private static readonly HttpClient _httpClient = new HttpClient();

        public static async Task Main(string[] args)
        {
            try
            {
                Console.WriteLine("=== IP Address Analyzer ===\n");

                // 1. Загружаем IP адреса из файла
                var ipAddresses = await LoadIpAddressesAsync("IPs.txt");
                Console.WriteLine($"Loaded {ipAddresses.Length} IP addresses from file.\n");

                // 2. Получаем данные для каждого IP
                var ipDataList = new ConcurrentBag<IpData>();
                var tasks = ipAddresses.Select(ip => ProcessIpAddressAsync(ip, ipDataList));
                await Task.WhenAll(tasks);

                // 3. Анализируем данные
                await AnalyzeAndDisplayResultsAsync(ipDataList.ToList());
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
                Console.WriteLine($"Stack Trace: {ex.StackTrace}");
            }

            Console.WriteLine("\nPress any key to exit...");
            Console.ReadKey();
        }

        private static async Task<string[]> LoadIpAddressesAsync(string filePath)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException($"File {filePath} not found.");

            var lines = await File.ReadAllLinesAsync(filePath);
            return lines.Where(line => !string.IsNullOrWhiteSpace(line))
                        .Select(line => line.Trim())
                        .ToArray();
        }

        private static async Task ProcessIpAddressAsync(string ip, ConcurrentBag<IpData> ipDataList)
        {
            try
            {
                var ipData = await GetIpDataAsync(ip);
                if (ipData != null)
                {
                    ipDataList.Add(ipData);
                    Console.WriteLine($"✓ Processed: {ip} ({ipData.Country}, {ipData.City})");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ Error processing {ip}: {ex.Message}");
            }
        }

        private static async Task<IpData> GetIpDataAsync(string ip)
        {
            try
            {
                var url = $"https://ipinfo.io/{ip}/json";
                var response = await _httpClient.GetStringAsync(url);
                var data = JsonConvert.DeserializeObject<IpData>(response);
                data.OriginalIp = ip; // Сохраняем оригинальный IP
                return data;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static async Task AnalyzeAndDisplayResultsAsync(List<IpData> ipDataList)
        {
            if (!ipDataList.Any())
            {
                Console.WriteLine("No IP data available for analysis.");
                return;
            }

            // 3. Группируем по странам
            var countryGroups = ipDataList
                .Where(d => !string.IsNullOrEmpty(d.Country))
                .GroupBy(d => d.Country.ToUpper())
                .Select(g => new CountryInfo
                {
                    CountryCode = g.Key,
                    Count = g.Count(),
                    Cities = g.Where(x => !string.IsNullOrEmpty(x.City))
                             .Select(x => x.City)
                             .Distinct(StringComparer.OrdinalIgnoreCase)
                             .OrderBy(c => c)
                             .ToList(),
                    Ips = g.Select(x => x.OriginalIp).ToList()
                })
                .OrderByDescending(g => g.Count)
                .ToList();

            // Выводим статистику по странам
            Console.WriteLine("\n=== COUNTRY STATISTICS ===");
            Console.WriteLine("=========================");
            foreach (var country in countryGroups)
            {
                Console.WriteLine($"{country.CountryCode} - {country.Count} IP(s)");
            }

            // 4. Анализируем страну с наибольшим количеством IP
            if (countryGroups.Any())
            {
                var topCountry = countryGroups.First();
                Console.WriteLine($"\n=== TOP COUNTRY: {topCountry.CountryCode} ===");
                Console.WriteLine($"Total IPs: {topCountry.Count}");
                
                if (topCountry.Cities.Any())
                {
                    Console.WriteLine("\nCities:");
                    foreach (var city in topCountry.Cities)
                    {
                        var cityIps = ipDataList
                            .Where(d => d.Country?.ToUpper() == topCountry.CountryCode && 
                                        d.City?.Equals(city, StringComparison.OrdinalIgnoreCase) == true)
                            .Select(d => d.OriginalIp)
                            .ToList();
                        
                        Console.WriteLine($"  • {city} ({cityIps.Count} IPs): {string.Join(", ", cityIps)}");
                    }
                }

                Console.WriteLine($"\nAll IPs for {topCountry.CountryCode}:");
                Console.WriteLine(string.Join(", ", topCountry.Ips.OrderBy(ip => ip)));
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

        [JsonIgnore]
        public string OriginalIp { get; set; }
    }

    public class CountryInfo
    {
        public string CountryCode { get; set; }
        public int Count { get; set; }
        public List<string> Cities { get; set; }
        public List<string> Ips { get; set; }
    }
}