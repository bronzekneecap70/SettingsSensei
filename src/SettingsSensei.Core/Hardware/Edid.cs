namespace SettingsSensei.Core.Hardware;

/// <summary>
/// Reads the maker and model name from a monitor's EDID block (the data a monitor sends to the PC).
/// </summary>
public static class Edid
{
    // Common PnP maker codes and the brand names people know.
    private static readonly Dictionary<string, string> Brands = new()
    {
        ["AOC"] = "AOC", ["GSM"] = "LG", ["SAM"] = "Samsung", ["SEC"] = "Samsung", ["DEL"] = "Dell",
        ["ACR"] = "Acer", ["ACI"] = "ASUS", ["AUS"] = "ASUS", ["BNQ"] = "BenQ", ["MSI"] = "MSI",
        ["GBT"] = "Gigabyte", ["HPN"] = "HP", ["HWP"] = "HP", ["LEN"] = "Lenovo", ["VSC"] = "ViewSonic",
        ["PHL"] = "Philips", ["SNY"] = "Sony", ["IVM"] = "iiyama", ["AOR"] = "Alienware", ["NEC"] = "NEC",
        ["HKC"] = "HKC", ["KTC"] = "KTC", ["XMI"] = "Xiaomi", ["MEI"] = "Panasonic", ["CMN"] = "Innolux",
        ["BOE"] = "BOE", ["AUO"] = "AU Optronics", ["SHP"] = "Sharp", ["TCL"] = "TCL", ["HSN"] = "Hisense",
        ["VIZ"] = "Vizio", ["ALI"] = "Alienware", ["CRV"] = "Corsair", ["RZR"] = "Razer",
    };

    /// <summary>Returns "maker model", for example "AOC 24G2SP", or null if the EDID is not valid.</summary>
    public static string? FriendlyName(byte[]? edid)
    {
        if (edid is null || edid.Length < 128) return null;
        byte[] header = { 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00 };
        for (var i = 0; i < header.Length; i++)
            if (edid[i] != header[i]) return null;

        var code = MakerCode(edid);
        var brand = code is not null && Brands.TryGetValue(code, out var b) ? b : code;
        var model = ModelName(edid);

        if (model is null) return brand;
        if (brand is null || model.StartsWith(brand, StringComparison.OrdinalIgnoreCase)) return model;
        return $"{brand} {model}";
    }

    /// <summary>The 3-letter PnP maker code, packed in bytes 8 and 9.</summary>
    public static string? MakerCode(byte[] edid)
    {
        var v = (edid[8] << 8) | edid[9];
        var chars = new[] { (v >> 10) & 31, (v >> 5) & 31, v & 31 };
        if (chars.Any(c => c is < 1 or > 26)) return null;
        return new string(chars.Select(c => (char)('A' + c - 1)).ToArray());
    }

    /// <summary>The "monitor name" text descriptor (tag 0xFC), if present.</summary>
    public static string? ModelName(byte[] edid)
    {
        foreach (var start in new[] { 54, 72, 90, 108 })
        {
            if (edid[start] != 0 || edid[start + 1] != 0 || edid[start + 2] != 0 || edid[start + 3] != 0xFC) continue;
            var chars = new List<char>();
            for (var i = start + 5; i < start + 18; i++)
            {
                if (edid[i] == 0x0A || edid[i] == 0x00) break;
                if (edid[i] is >= 0x20 and < 0x7F) chars.Add((char)edid[i]);
            }
            var name = new string(chars.ToArray()).Trim();
            return name.Length == 0 ? null : name;
        }
        return null;
    }

    /// <summary>
    /// The panel's real (native) resolution: the first detailed timing descriptor, which EDID
    /// defines as the preferred mode. Larger modes in the Windows list can be ones the monitor
    /// only accepts and scales down (for example a 4K input on a 1440p panel, or NVIDIA DSR).
    /// </summary>
    public static Resolution? PreferredResolution(byte[]? edid)
    {
        if (edid is null || edid.Length < 72) return null;
        if (edid[54] == 0 && edid[55] == 0) return null; // pixel clock 0 = not a timing descriptor
        var width = edid[56] | ((edid[58] & 0xF0) << 4);
        var height = edid[59] | ((edid[61] & 0xF0) << 4);
        return width >= 640 && height >= 480 ? new Resolution(width, height) : null;
    }
}
