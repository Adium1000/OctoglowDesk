namespace OctoglowSender;

internal readonly record struct DuoSourceStatus(bool Error,string Message);
internal static class DuoTelemetryStatus
{
    private static string Text(bool english,string ro,string en)=>english?en:ro;
    internal static DuoSourceStatus For(DuoTelemetry config,string key,bool english)
    {
        if(!config.Errors.Contains(key))return new(false,"");
        return new(true,key=="monitor"?Text(english,"Monitor indisponibil","Monitor unavailable"):Text(english,"Sursa nu este disponibilă","Source unavailable"));
    }
}
