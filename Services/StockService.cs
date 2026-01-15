using System.Net.Http;
using System.Text.RegularExpressions;
using System.Globalization;
using ScreenCapture.Models;

namespace ScreenCapture.Services;

public class StockService
{
    private readonly HttpClient _httpClient = new();
    private static readonly Random _random = new();

    public async Task<List<StockInfo>> GetStockDataAsync(string symbols)
    {
        var stockList = new List<StockInfo>();
        if (string.IsNullOrWhiteSpace(symbols)) return stockList;

        var rawSymbols = symbols.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (rawSymbols.Length == 0) return stockList;

        var apiSymbols = new List<string>();
        
        foreach (var sym in rawSymbols)
        {
            var cleanSym = sym.ToLower();
            if (Regex.IsMatch(cleanSym, "^[a-z]+$") && !cleanSym.StartsWith("sh") && !cleanSym.StartsWith("sz") && !cleanSym.StartsWith("gb_"))
            {
                apiSymbols.Add($"gb_{cleanSym}");
            }
            else
            {
                apiSymbols.Add(cleanSym);
            }
        }

        var providers = new[]
        {
            "Sina",
            "Tencent",
            "EastMoney"
        };

        foreach (var provider in providers)
        {
            try
            {
                var result = await FetchFromProvider(provider, apiSymbols, rawSymbols);
                if (result.Count > 0)
                {
                    return result;
                }
            }
            catch
            {
                continue;
            }
        }

        return stockList;
    }

    private async Task<List<StockInfo>> FetchFromProvider(string provider, List<string> apiSymbols, string[] rawSymbols)
    {
        var stockList = new List<StockInfo>();
        string requestUrl;

        switch (provider)
        {
            case "Tencent":
                requestUrl = $"http://qt.gtimg.cn/q={string.Join(",", apiSymbols)}";
                break;
            case "EastMoney":
                requestUrl = $"http://push2.eastmoney.com/api/qt/ulist.np/get?fltt=2&invt=2&fields=f1,f2,f3,f4,f5,f6,f7,f8,f9,f10,f12,f13,f14,f15,f16,f17,f18,f20,f21,f23,f24,f25,f22,f11,f62,f128,f136,f115,f152&secids={string.Join(",", apiSymbols.Select(s => ConvertToEastMoneyId(s)))}";
                break;
            default:
                requestUrl = $"http://hq.sinajs.cn/list={string.Join(",", apiSymbols)}";
                break;
        }

        var response = await _httpClient.GetAsync(requestUrl);
        response.EnsureSuccessStatusCode();
        
        var responseBytes = await response.Content.ReadAsByteArrayAsync();
        var responseString = System.Text.Encoding.UTF8.GetString(responseBytes);

        switch (provider)
        {
            case "Tencent":
                return ParseTencentResponse(responseString, rawSymbols);
            case "EastMoney":
                return ParseEastMoneyResponse(responseString, rawSymbols);
            default:
                return ParseSinaResponse(responseString, rawSymbols);
        }
    }

    private string ConvertToEastMoneyId(string symbol)
    {
        if (symbol.StartsWith("sh"))
            return $"1.{symbol.ToUpper()}";
        if (symbol.StartsWith("sz"))
            return $"0.{symbol.ToUpper()}";
        if (symbol.StartsWith("gb_"))
            return $"116.{symbol.Substring(3).ToUpper()}";
        return symbol;
    }

    private List<StockInfo> ParseSinaResponse(string response, string[] rawSymbols)
    {
        var stockList = new List<StockInfo>();
        var lines = response.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        
        // Regex to parse: var hq_str_sz000001="Payh,10.00,...";
        var regex = new Regex(@"var\s+hq_str_([a-zA-Z0-9_]+)\s*=\s*""([^""]*)""");

        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var match = regex.Match(line);
            
            if (!match.Success) continue;
            
            var symbolCode = match.Groups[1].Value;
            var data = match.Groups[2].Value;
            var values = data.Split(',');

            if (values.Length < 4) continue;

            var displaySymbol = symbolCode.StartsWith("gb_") ? symbolCode.Substring(3).ToUpper() : symbolCode.ToUpper();
            var info = new StockInfo { Symbol = displaySymbol };

            if (symbolCode.StartsWith("gb_"))
            {
                if (decimal.TryParse(values[1], NumberStyles.Any, CultureInfo.InvariantCulture, out var current)) info.Price = current;
                if (decimal.TryParse(values[4], NumberStyles.Any, CultureInfo.InvariantCulture, out var change)) info.Change = change;
                if (decimal.TryParse(values[2], NumberStyles.Any, CultureInfo.InvariantCulture, out var pct)) info.ChangePercent = pct;
                if (decimal.TryParse(values[5], NumberStyles.Any, CultureInfo.InvariantCulture, out var open)) info.Open = open;
                info.PreviousClose = info.Price - info.Change;
            }
            else
            {
                if (decimal.TryParse(values[3], NumberStyles.Any, CultureInfo.InvariantCulture, out var current)) info.Price = current;
                if (decimal.TryParse(values[2], NumberStyles.Any, CultureInfo.InvariantCulture, out var prevClose)) info.PreviousClose = prevClose;
                if (decimal.TryParse(values[1], NumberStyles.Any, CultureInfo.InvariantCulture, out var open)) info.Open = open;

                if (info.PreviousClose != 0)
                {
                    info.Change = info.Price - info.PreviousClose;
                    info.ChangePercent = Math.Round((info.Change / info.PreviousClose) * 100, 2);
                }
            }

            stockList.Add(info);
        }

        return stockList;
    }

    private List<StockInfo> ParseTencentResponse(string response, string[] rawSymbols)
    {
        var stockList = new List<StockInfo>();
        var lines = response.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (!line.Contains("~")) continue;

            var values = line.Split('~');
            if (values.Length < 5) continue;

            var symbol = values[0].Replace("v_", "").ToUpper();
            var info = new StockInfo { Symbol = symbol };

            if (decimal.TryParse(values[3], NumberStyles.Any, CultureInfo.InvariantCulture, out var current)) info.Price = current;
            if (decimal.TryParse(values[4], NumberStyles.Any, CultureInfo.InvariantCulture, out var prevClose)) info.PreviousClose = prevClose;
            if (decimal.TryParse(values[5], NumberStyles.Any, CultureInfo.InvariantCulture, out var open)) info.Open = open;

            if (info.PreviousClose != 0)
            {
                info.Change = info.Price - info.PreviousClose;
                info.ChangePercent = Math.Round((info.Change / info.PreviousClose) * 100, 2);
            }

            stockList.Add(info);
        }

        return stockList;
    }

    private List<StockInfo> ParseEastMoneyResponse(string response, string[] rawSymbols)
    {
        var stockList = new List<StockInfo>();

        try
        {
            var jsonStart = response.IndexOf("\"data\":");
            var jsonEnd = response.LastIndexOf("}");
            if (jsonStart == -1 || jsonEnd == -1) return stockList;

            var dataJson = response.Substring(jsonStart + 7, jsonEnd - jsonStart - 7);
            var items = dataJson.Split(new[] { "},{" }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var item in items)
            {
                var match = Regex.Match(item, "\"f12\":\"([^\"]+)\"");
                if (!match.Success) continue;

                var symbol = match.Groups[1].Value;
                var info = new StockInfo { Symbol = symbol };

                var priceMatch = Regex.Match(item, "\"f2\":([\\d.-]+)");
                var prevCloseMatch = Regex.Match(item, "\"f3\":([\\d.-]+)");
                var openMatch = Regex.Match(item, "\"f4\":([\\d.-]+)");

                if (priceMatch.Success && decimal.TryParse(priceMatch.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var price))
                    info.Price = price;
                if (prevCloseMatch.Success && decimal.TryParse(prevCloseMatch.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var prevClose))
                    info.PreviousClose = prevClose;
                if (openMatch.Success && decimal.TryParse(openMatch.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var open))
                    info.Open = open;

                if (info.PreviousClose != 0)
                {
                    info.Change = info.Price - info.PreviousClose;
                    info.ChangePercent = Math.Round((info.Change / info.PreviousClose) * 100, 2);
                }

                stockList.Add(info);
            }
        }
        catch
        {
            return stockList;
        }

        return stockList;
    }
}
