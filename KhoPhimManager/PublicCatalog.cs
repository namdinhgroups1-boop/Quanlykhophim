using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
namespace KhoPhimManager;
public sealed record CatalogFilm(string Id,string Title,string Cover,int? Count,string Tags);
public static class PublicCatalog
{
    static readonly HttpClient Http=new(new HttpClientHandler{AutomaticDecompression=DecompressionMethods.All,AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(30)};
    static string Clean(string s)=>Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(s,"<[^>]+>"," ")),@"\s+"," ").Trim();
    static string Attr(string s,string attr){var m=Regex.Match(s,"(?:^|\\s)"+attr+"\\s*=\\s*(['\"])(.*?)\\1",RegexOptions.IgnoreCase|RegexOptions.Singleline);return m.Success?WebUtility.HtmlDecode(m.Groups[2].Value):"";}
    public static CatalogFilm[] Parse(string html){var list=new List<CatalogFilm>();foreach(Match m in Regex.Matches(html,@"<a\b([^>]*)>(.*?)</a\s*>",RegexOptions.IgnoreCase|RegexOptions.Singleline,TimeSpan.FromSeconds(3))){
        var href=Attr(m.Groups[1].Value,"href");if(!Uri.TryCreate(new Uri("https://hongguoduanju.com"),href,out var u)||u.Host is not ("hongguoduanju.com" or "www.hongguoduanju.com")||u.AbsolutePath!="/detail")continue;
        var id=Regex.Match(u.Query,@"(?:[?&])series_id=([0-9]{1,32})(?:&|$)").Groups[1].Value;if(id.Length==0)continue;
        var body=m.Groups[2].Value;var img=Regex.Match(body,@"<img\b[^>]*>",RegexOptions.IgnoreCase).Value;var title=Attr(img,"alt");if(title.Length==0)title=Attr(m.Groups[1].Value,"title");if(title.Length==0){var heading=Regex.Match(body,@"<h[1-6]\b[^>]*>(.*?)</h[1-6]>",RegexOptions.IgnoreCase|RegexOptions.Singleline);if(heading.Success)title=Clean(heading.Groups[1].Value);}
        var text=Clean(body);var count=Regex.Match(text,@"(?:全|更新至|共)\s*(\d+)\s*集");if(title.Length==0)title=Regex.Replace(text,@"^(?:全|更新至|共)\s*\d+\s*集\s*","").Trim();if(title.Length==0||title=="红果短剧")continue;
        var cover=Attr(img,"data-src");if(cover.Length==0)cover=Attr(img,"src");if(!Uri.TryCreate(new Uri("https://hongguoduanju.com"),cover,out var cu)||cu.Scheme!="https"||cover.Length==0)cover="";else cover=cu.AbsoluteUri;
        list.Add(new(id,title,cover,int.TryParse(count.Groups[1].Value,out var n)?n:null,""));}
        return list.DistinctBy(f=>f.Id).ToArray();}
    public static bool Valid(Uri? u)=>u is not null&&u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo.Length==0&&(u.Host is "hongguoduanju.com" or "www.hongguoduanju.com");
    public sealed record Menu(string Label,Uri Url);
    public static Menu[] Menus(string html,Uri source){var result=new List<Menu>();foreach(Match m in Regex.Matches(html,@"<a\b([^>]*)>(.*?)</a\s*>",RegexOptions.IgnoreCase|RegexOptions.Singleline,TimeSpan.FromSeconds(3))){var href=Attr(m.Groups[1].Value,"href");if(href.Length==0||!Uri.TryCreate(source,href,out var u)||!Valid(u))continue;var path=u.AbsolutePath; if(!(path=="/"||path=="/category"||path.StartsWith("/category/")||path.StartsWith("/rank/")||path=="/rank"||path.StartsWith("/community")))continue;var label=Clean(m.Groups[2].Value);if(label.Length==0||label.Length>35||Regex.IsMatch(label,@"^\d+$")||label=="查看全部")continue; if(u.Query.Contains("page="))continue;result.Add(new(label,u));}return result.DistinctBy(x=>x.Url.AbsoluteUri).ToArray();}
    public static async Task<string> Html(Uri source,CancellationToken ct){using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(45));ct=timeout.Token;if(!Valid(source))throw new IOException("Chỉ hỗ trợ tên miền Hồng Quả chính thức qua HTTPS.");for(int i=0;i<5;i++){using var req=new HttpRequestMessage(HttpMethod.Get,source);req.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/131.0.0.0 Safari/537.36");using var response=await Http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,ct);if((int)response.StatusCode is >=300 and <400&&response.Headers.Location is Uri target){var u=target.IsAbsoluteUri?target:new Uri(source,target);if(!Valid(u))throw new IOException("Chuyển hướng ngoài Hồng Quả.");source=u;continue;}response.EnsureSuccessStatusCode();using var stream=await response.Content.ReadAsStreamAsync(ct);using var ms=new MemoryStream();var b=new byte[8192];int n;while((n=await stream.ReadAsync(b,ct))>0){if(ms.Length+n>12*1024*1024)throw new IOException("Trang quá lớn.");ms.Write(b,0,n);}return System.Text.Encoding.UTF8.GetString(ms.ToArray());}throw new IOException("Quá nhiều chuyển hướng.");}
    public static async Task<CatalogFilm[]> Fetch(string path,int page,CancellationToken ct)=>Parse(await Html(new Uri("https://hongguoduanju.com"+path+"?page="+page),ct));
    public static string Cache(string path,int page)=>Path.Combine(Settings.DataDirectory,"catalog",FilmOnline.Key(path,page.ToString())+".json");
}
