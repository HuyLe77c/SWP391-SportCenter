namespace SportsCenterManagement.Infrastructure.Payments.SePay;

public static class SePayBanks
{
    public static bool IsSupported(string value) => Normalize(value) is "VIETCOMBANK" or "MBBANK" or "ACB" or "BIDV" or "TECHCOMBANK" or "VIETINBANK" or "VPBANK" or "TPBANK";
    public static string Bin(string value) => Normalize(value) switch
    {
        "VIETCOMBANK" => "970436",
        "MBBANK" => "970422",
        "ACB" => "970416",
        "BIDV" => "970418",
        "TECHCOMBANK" => "970407",
        "VIETINBANK" => "970415",
        "VPBANK" => "970432",
        "TPBANK" => "970423",
        _ => "",
    };
    public static string Normalize(string text) => text.Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant() switch
        {
            "VCB" or "970436" or "VIETCOMBANK" => "VIETCOMBANK",
            "MB" or "MBB" or "970422" or "MBBANK" => "MBBANK",
            "ACB" or "970416" => "ACB", "BIDV" or "970418" => "BIDV",
            "TCB" or "970407" or "TECHCOMBANK" => "TECHCOMBANK",
            "ICB" or "970415" or "VIETINBANK" => "VIETINBANK",
            "VPB" or "970432" or "VPBANK" => "VPBANK",
            "TPB" or "970423" or "TPBANK" => "TPBANK",
            var other => other,
        };
}
