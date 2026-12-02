using System.Text.Json;
namespace VBrowser.Core;

public static class ScriptJson
{
    // Native engines return a JSON string; MAUI's public WebView API removes
    // its outer quotes but leaves the JSON string's escapes in place.
    public static JsonDocument ParseObject(string? result)
    {
        if(string.IsNullOrWhiteSpace(result))throw new JsonException("The website did not return app details.");
        JsonDocument document;
        try{document=JsonDocument.Parse(result);}
        catch(JsonException){
            var decoded=JsonSerializer.Deserialize<string>("\""+result+"\"");
            document=JsonDocument.Parse(decoded??"null");
        }
        if(document.RootElement.ValueKind==JsonValueKind.String){
            var decoded=document.RootElement.GetString();document.Dispose();
            document=JsonDocument.Parse(decoded??"null");
        }
        if(document.RootElement.ValueKind!=JsonValueKind.Object){document.Dispose();throw new JsonException("The website did not return an app-details object.");}
        return document;
    }
}
