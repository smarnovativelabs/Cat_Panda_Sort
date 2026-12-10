using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using ArabicSupport;
namespace CatPanda
{
    public static class LabArabic
    {
        static readonly Regex Numbers=new Regex(@"[+$€£-]?\d[\d,.]*(?:\s*/\s*\d[\d,.]*)?(?:%|x)?",RegexOptions.CultureInvariant);
        public static string Shape(string logical)
        {
            if(string.IsNullOrEmpty(logical))return logical;
            return string.Join("\n",logical.Split('\n').Select(Line));
        }
        static string Line(string line)
        {
            var spans=new Dictionary<string,string>();
            string safe=Numbers.Replace(line,m=>{string token="LOCNUMBER"+new string('Z',spans.Count+1)+"END";spans[token]=m.Value;return token;});
            string shaped=ArabicFixer.Fix(safe,true,false);
            foreach(var span in spans)shaped=shaped.Replace(span.Key,span.Value);
            return shaped;
        }
    }
}
