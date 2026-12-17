using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;


namespace PhoenixNetCheck
{
    static class ZapretUpdates
    {
        const string Repo = "Flowseal/zapret-discord-youtube";
        const string Prefix = "zapret-discord-youtube-";
        const string Bundled = "2.0.0";
        const string BundledHash = "d684dd566ff286a4c4fc5615e06455058859f01e98142e2853468a9509ac3d70";
        public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhoenixNetCheck", "Zapret");
        static readonly Regex Stable = new Regex(@"^\d+\.\d+\.\d+$");

        static bool Ready(string path) {
            return File.Exists(Path.Combine(path, "general.bat"))
                && (File.Exists(Path.Combine(path, @"bin\winws2.exe")) || File.Exists(Path.Combine(path, @"bin\winws.exe")))
                && Directory.Exists(Path.Combine(path, "lists"));
        }

        static string Latest() {
            return Directory.GetDirectories(Root, Prefix+"*").Where(Ready)
                .Select(p=>Path.GetFileName(p).Substring(Prefix.Length)).Where(v=>Stable.IsMatch(v))
                .OrderByDescending(v=>Version.Parse(v)).FirstOrDefault();
        }

        static Stream Download(string url, int limit) {
            var request=(HttpWebRequest)WebRequest.Create(url);
            request.UserAgent="PhoenixNetCheck"; request.Timeout=10000; request.ReadWriteTimeout=10000;
            var data=new MemoryStream();
            using(var response=request.GetResponse())
            using(var source=response.GetResponseStream()) {
                var buffer=new byte[32768]; int count;
                while((count=source.Read(buffer,0,buffer.Length))>0) {
                    if(data.Length+count>limit) throw new InvalidDataException("Слишком большой ответ GitHub.");
                    data.Write(buffer,0,count);
                }
            }
            data.Position=0; return data;
        }

        static void PrepareLists(string folder) {
            foreach(var name in new[]{"list-general-user.txt","list-exclude-user.txt"}) {
                var path=Path.Combine(folder,"lists",name);
                if(!File.Exists(path))File.WriteAllText(path,"domain.example.abc\r\n");
            }
            Zapret.AddExclude(folder);
        }

        static void Install(Stream zip, string version, string digest, string previous) {
            string target=Path.Combine(Root,Prefix+version);
            if(Ready(target)) return;
            using(var sha=SHA256.Create()) {
                string hash=BitConverter.ToString(sha.ComputeHash(zip)).Replace("-","");
                if(!hash.Equals(digest,StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("SHA-256 архива не совпал.");
            }
            zip.Position=0;
            string stage=Path.Combine(Root,"stage-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try {
                string prefix=Prefix+version+"/";
                using(var archive=new ZipArchive(zip,ZipArchiveMode.Read,true)) {
                    long size=0;
                    foreach(var entry in archive.Entries) {
                        if(!entry.FullName.StartsWith(prefix,StringComparison.Ordinal)) throw new InvalidDataException("Неизвестная структура архива.");
                        string rel=entry.FullName.Substring(prefix.Length).TrimEnd('/');
                        if(rel=="") continue;
                        if(rel.Split('/').Any(s=>s.Length==0 || s=="." || s==".." || s.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || s.EndsWith(".") || s.EndsWith(" ")))
                            throw new InvalidDataException("Недопустимый путь в архиве.");
                        string path=Path.Combine(stage,rel.Replace('/',Path.DirectorySeparatorChar));
                        if(entry.FullName.EndsWith("/")) {Directory.CreateDirectory(path);continue;}
                        size+=entry.Length;
                        if(size>96*1024*1024 || archive.Entries.Count>2048) throw new InvalidDataException("Превышен размер пакета.");
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        using(var output=new FileStream(path,FileMode.CreateNew))
                        using(var input=entry.Open()) input.CopyTo(output);
                    }
                }
                if(!Ready(stage)) throw new InvalidDataException("В архиве отсутствуют файлы Zapret.");
                if(previous!=null) {
                    string lists=Path.Combine(Root,Prefix+previous,"lists");
                    foreach(string file in Directory.GetFiles(lists,"*-user.txt"))
                        File.Copy(file,Path.Combine(stage,"lists",Path.GetFileName(file)),true);
                }
                PrepareLists(stage);
                using(var license=Assembly.GetExecutingAssembly().GetManifestResourceStream("Phoenix.Zapret.License"))
                using(var output=File.Create(Path.Combine(stage,"PHOENIX-Zapret-LICENSE.txt"))) license.CopyTo(output);
                try {Directory.Move(stage,target);} catch(IOException) {if(!Ready(target))throw;}
            } finally {if(Directory.Exists(stage))Directory.Delete(stage,true);}
        }

        public static CheckResult Check() {
            var result=new CheckResult{Id="zapret-update",Name="Обновление Zapret",Status=St.Warn};
            string current=null;
            try {
                Directory.CreateDirectory(Root);
                current=Latest();
                if(current==null || Version.Parse(current)<Version.Parse(Bundled)) {
                    using(var zip=Assembly.GetExecutingAssembly().GetManifestResourceStream("Phoenix.Zapret.zip"))
                        Install(zip,Bundled,BundledHash,current);
                    current=Bundled;
                }
                PrepareLists(Path.Combine(Root,Prefix+current));
                string releases="https://github.com/"+Repo+"/releases/";
                var request=(HttpWebRequest)WebRequest.Create(releases+"latest");
                request.UserAgent="PhoenixNetCheck"; request.Method="HEAD"; request.AllowAutoRedirect=false;
                request.Timeout=10000;
                string tag;
                using(var response=(HttpWebResponse)request.GetResponse()) {
                    var redirect=new Uri(request.RequestUri,response.Headers["Location"]);
                    if(redirect.GetLeftPart(UriPartial.Path).StartsWith(releases+"tag/",StringComparison.Ordinal))
                        tag=redirect.Segments.Last();
                    else throw new InvalidDataException("Неизвестный адрес релиза GitHub.");
                }
                if(!Stable.IsMatch(tag))throw new InvalidDataException("Неизвестный формат версии GitHub.");
                if(Version.Parse(tag)>Version.Parse(current)) {
                    string name=Prefix+tag+".zip";
                    string digest;
                    using(var stream=Download(releases+"expanded_assets/"+tag,1024*1024))
                    using(var reader=new StreamReader(stream)) {
                        var rows=Regex.Matches(reader.ReadToEnd(),@"<clipboard-copy\b[^>]+>");
                        var row=rows.Cast<Match>().SingleOrDefault(m=>m.Value.Contains("digest for "+name+"\""));
                        var match=Regex.Match(row==null?"":row.Value,"value=\"sha256:([a-fA-F0-9]{64})\"");
                        if(!match.Success)throw new InvalidDataException("Не найдена контрольная сумма ZIP на GitHub.");
                        digest=match.Groups[1].Value;
                    }
                    using(var zip=Download("https://github.com/"+Repo+"/releases/download/"+tag+"/"+name,32*1024*1024))
                        Install(zip,tag,digest,current);
                    current=tag;
                }
                result.Status=St.Ok;result.Detail="Готова версия "+current+". Используется при следующем запуске из этой папки.";
            } catch(Exception e) {
                result.Detail=(current==null?"Пакет не установлен.":"Доступна локальная версия "+current+".")+" Обновление: "+e.Message;
            }
            return result;
        }
    }
}
