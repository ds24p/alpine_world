using System.Collections.Generic;
using System.Linq;
using Alpine.Expansion;
namespace Alpine.PhaseB.Editor
{
    public static class PhaseBLayout
    {
        public static List<RouteRequest> Requests(bool slice)
        {
            var list=new List<RouteRequest>();
            void Add(string text,TrailDifficulty d){foreach(string p in text.Split(' ')){var ids=p.Split('/');list.Add(new RouteRequest(Id(ids[0]),Id(ids[1]),d));}}
            if(slice){Add("J14/HD HD/J13 J13/LD LD/J14 J14/J02 J13/V10",TrailDifficulty.Easy);return list;}
            Add("S/J01 J01/J02 J02/J14 J14/J13 J05/J03 J03/J01 J02/J05 J14/HD HD/J13 J13/LD J14/LD J05/J06 J06/J07 J07/J08 J05/LA LA/J06 J07/LB J08/LC J03/J04 J04/HA J16/LE LE/HE HE/J17 J09/J07 J08/J09 J20/HF V03/LC V07/HF V10/J13 V10/J14",TrailDifficulty.Easy);
            Add("J09/HC HC/J17 J13/J12 J12/J05 J08/J10 J10/J11 J11/J12 J10/HB HB/J07 LB/J17 LC/J09 J04/J15 J15/J16 J16/J17 J17/J18 J18/J09 J06/J04 HA/J15 J18/J19 J19/J20 J20/J21 J21/J22 J22/J23 J23/J10 J11/J23 HF/LF LF/J19 J05/V01 J12/V01 J10/V02 J12/V04 J11/V04 J23/V05 J22/V05 J21/V06 J18/V08 J11/PW PW/J23 PW/J12 J22/PNW PNW/J23",TrailDifficulty.Moderate);
            Add("J22/J24 J24/J21 V01/SA V02/SC V04/SD V05/SE V06/SF V08/SB V08/SG J19/V09 V09/SH J24/V06",TrailDifficulty.Difficult);
            return list;
        }
        static string Id(string s){if(s=="S")return "entrance";if(s=="PW")return "pass-west";if(s=="PNW")return "pass-northwest";return s[0]=='J'?"junction-"+s.Substring(1):s[0]=='V'?"view-"+int.Parse(s.Substring(1)).ToString("00"):s[0]=='L'?"lake-"+s.Substring(1).ToLowerInvariant():s[0]=='H'?"hut-"+s.Substring(1).ToLowerInvariant():"summit-"+s.Substring(1).ToLowerInvariant();}
        public static IEnumerable<WorldLandmark> Landmarks(ExpandedWorld w,List<RouteRequest> requests)
        {var ids=new HashSet<string>(requests.SelectMany(r=>new[]{r.a,r.b}));return w.landmarks.Where(l=>ids.Contains(l.id)).OrderBy(l=>l.id);}
    }
}
