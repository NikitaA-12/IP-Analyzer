# IP Analyzer

Консольное приложение на C# для анализа IP-адресов с использованием API ipinfo.io.

## Описание
Приложение загружает список IP-адресов из файла, получает по ним геоданные через API, анализирует распределение по странам и выводит города для страны с наибольшим количеством IP-адресов. Поддерживает кэширование, логирование, ретраи и экспорт результатов.

## Функциональность
- Загрузка IP-адресов из файла `IPs.txt`
- Получение геоданных через API `https://ipinfo.io/{ip}/json`
- Кэширование результатов (файл `ip_cache.json`)
- Статистика по странам (количество IP на каждую страну)
- Вывод городов и IP для страны-лидера
- Экспорт результатов в JSON и CSV
- Подробное логирование (`ip_analyzer.log`)
- Обработка ошибок и повторные попытки запросов
- Ограничение параллельных запросов (throttling)

## Технологии
- C# .NET 8.0
- HttpClient
- Newtonsoft.Json
- LINQ
- Concurrent collections (Parallel processing)

## Требования
- .NET SDK 8.0 или выше
- Доступ в интернет (для запросов к ipinfo.io)
- Операционная система: Windows, Linux, macOS

## Использование
1. Поместите файл с IP-адресами (IPs.txt) в папку с программой (каждый IP на новой строке).
2. Запустите приложение: `dotnet run`.
3. Получите статистику в консоли, логи в ip_analyzer.log, кэш в ip_cache.json, результаты в results.json и results.csv.

## Зависимости
- Установите .NET SDK 8.0.
- Восстановите пакеты: `dotnet restore`.

## Выходные файлы
- ip_analyzer.log — лог работы программы
- ip_cache.json — кэш полученных данных
- results.json — результаты анализа в JSON
- results.csv — результаты анализа в CSV 

## Ограничения
- Без аутентификации: ~1000 запросов/день (shared по IP).
- С бесплатным token: неограниченно для базовых данных; для полного — до 50k/месяц или платные планы.
- Приложение использует задержку 1 секунда между запросами для соблюдения rate-limit.

## Пример вывода 
```console

=== IP Address Analyzer ===

Loaded 11 IP addresses from file.

✓ From cache: 5.18.233.41 (RU, Saint Petersburg)
✓ From cache: 91.203.56.188 (GB, London)       
✓ From cache: 46.147.120.9 (RU, Rostov-na-Donu)
✓ From cache: 89.163.214.77 (DE, Düsseldorf)   
✓ From cache: 138.201.95.12 (DE, Falkenstein)  
✓ From cache: 54.182.91.203 (US, Boardman)     
✓ From cache: 51.158.102.66 (FR, Paris)        
✓ From cache: 133.242.187.19 (JP, Iida)        
✓ From cache: 3.120.54.98 (DE, Frankfurt am Main)
✓ From cache: 177.72.34.90 (BR, Casa Branca)     
✓ From cache: 203.12.89.45 (CN, Beijing)

=== COUNTRY STATISTICS ===
=========================
DE - 3; RU - 2; CN - 1; US - 1; JP - 1; GB - 1; BR - 1; FR - 1

=== TOP COUNTRY: DE ===
Total IPs: 3

Cities:
  • Düsseldorf (1 IPs): 89.163.214.77
  • Falkenstein (1 IPs): 138.201.95.12
  • Frankfurt am Main (1 IPs): 3.120.54.98

All IPs for DE:
138.201.95.12, 3.120.54.98, 89.163.214.77

✓ From cache: 133.242.187.19 (JP, Iida)
✓ From cache: 3.120.54.98 (DE, Frankfurt am Main)
✓ From cache: 177.72.34.90 (BR, Casa Branca)
✓ From cache: 203.12.89.45 (CN, Beijing)

=== COUNTRY STATISTICS ===
=========================
DE - 3; RU - 2; CN - 1; US - 1; JP - 1; GB - 1; BR - 1; FR - 1

=== TOP COUNTRY: DE ===
Total IPs: 3

Cities:
  • Düsseldorf (1 IPs): 89.163.214.77
  • Falkenstein (1 IPs): 138.201.95.12
  • Frankfurt am Main (1 IPs): 3.120.54.98

All IPs for DE:
138.201.95.12, 3.120.54.98, 89.163.214.77

=== COUNTRY STATISTICS ===
=========================
DE - 3; RU - 2; CN - 1; US - 1; JP - 1; GB - 1; BR - 1; FR - 1

=== TOP COUNTRY: DE ===
Total IPs: 3

Cities:
  • Düsseldorf (1 IPs): 89.163.214.77
  • Falkenstein (1 IPs): 138.201.95.12
  • Frankfurt am Main (1 IPs): 3.120.54.98

All IPs for DE:
138.201.95.12, 3.120.54.98, 89.163.214.77


Cities:
  • Düsseldorf (1 IPs): 89.163.214.77
  • Falkenstein (1 IPs): 138.201.95.12
  • Frankfurt am Main (1 IPs): 3.120.54.98

All IPs for DE:
138.201.95.12, 3.120.54.98, 89.163.214.77

  • Frankfurt am Main (1 IPs): 3.120.54.98

All IPs for DE:
138.201.95.12, 3.120.54.98, 89.163.214.77

138.201.95.12, 3.120.54.98, 89.163.214.77

Program completed successfully!
Program completed successfully!
Results exported to: results.json, results.csv
Results exported to: results.json, results.csv
Log file: ip_analyzer.log
Cache file: ip_cache.json
```