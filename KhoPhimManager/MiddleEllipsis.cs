using System.Globalization;
using System.Text.RegularExpressions;

namespace KhoPhimManager;

// Pure text fitting, shared by the WPF renderer and regression tests. Never alters file data.
public static class MiddleEllipsis
{
    static readonly Regex SeasonTail=new(@"(?:\s+S\s*\d+)?\.(?:mp4|mp3|srt)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    public static string Fit(string text,double width,Func<string,double> measure)
    {
        if(string.IsNullOrEmpty(text)||width<=0)return "";
        if(measure(text)<=width)return text;
        const string dots="...";
        if(measure(dots)>width)return "";
        int[] starts=StringInfo.ParseCombiningCharacters(text);
        int n=starts.Length;
        if(n<2)return dots;
        string Prefix(int count)=>count==0?"":text[..(count==n?text.Length:starts[count])];
        string Suffix(int count)=>count==0?"":text[starts[n-count]..];
        var tail=SeasonTail.Match(text);
        int preferred=tail.Success?Math.Min(n-1,StringInfo.ParseCombiningCharacters(tail.Value.TrimStart()).Length):1;
        string Candidate(int kept){
            int suffix=Math.Min(kept-1,Math.Max(preferred,kept/2));
            return Prefix(kept-suffix)+dots+Suffix(suffix);
        }
        // Prefer the season/extension. If even that cannot fit with a prefix,
        // gracefully shorten the suffix as well, without splitting Unicode graphemes.
        int low=2,high=n-1;string best=dots;
        while(low<=high){int mid=low+(high-low)/2;string candidate=Candidate(mid);
            if(measure(candidate)<=width){best=candidate;low=mid+1;}else high=mid-1;}
        if(best!=dots)return best;
        string minimum=Prefix(1)+dots+Suffix(1);
        return measure(minimum)<=width?minimum:dots;
    }
}
