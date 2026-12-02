using System.Security.Cryptography;
using System.Text;
namespace VBrowser.Core;
public static class DownloadedPdfPolicy
{
    public static string? SourceKey(string? value)
    {
        if(!Uri.TryCreate(value,UriKind.Absolute,out var uri)||!BrowserPolicy.IsWeb(uri))return null;
        if(uri.Scheme=="https"&&(uri.IdnHost=="google.com"||uri.IdnHost.EndsWith(".google.com",StringComparison.OrdinalIgnoreCase))&&uri.AbsolutePath=="/url"){
            var part=uri.Query.TrimStart('?').Split('&').FirstOrDefault(x=>x.StartsWith("url=",StringComparison.Ordinal));
            if(part is not null){
                try{var target=new Uri(Uri.UnescapeDataString(part[4..].Replace("+"," ")));if(BrowserPolicy.IsWeb(target))uri=target;}catch(UriFormatException){}
            }
        }
        var source=new UriBuilder(uri){Fragment=""}.Uri.AbsoluteUri;
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source)));
    }
    public static string? ZoneSourceKey(string metadata)
    {
        if(metadata.Length>16384)return null;
        var inZone=false;
        foreach(var line in metadata.Split('\n').Select(x=>x.Trim())){
            if(line.StartsWith('[')){inZone=line.Equals("[ZoneTransfer]",StringComparison.OrdinalIgnoreCase);continue;}
            if(inZone&&line.StartsWith("HostUrl=",StringComparison.OrdinalIgnoreCase))return SourceKey(line[8..]);
        }
        return null;
    }
}
