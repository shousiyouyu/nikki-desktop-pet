using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

internal enum ChatSpeaker { Nuannuan, Daming }
internal sealed class CharacterBubble
{
    public ChatSpeaker Speaker;public string Text;
    public string Name {get{return Speaker==ChatSpeaker.Daming?"大喵":"暖暖";}}
    public string HistoryText {get{return "【"+Name+"】"+Text;}}
}

// Turns model replies into short, speaker-aware bubbles without another API call.
internal static class ChatReplyFormatter
{
    internal const string Instructions="你同时扮演暖暖和大喵，由同一次回复自然安排两位角色发言，保持各自身份和人设。每条消息独占一个短段落，段首只用【暖暖】或【大喵】标记发言者，气泡之间空一行；正文不要重复署名，不输出JSON/XML或消息编号。普通聊天以暖暖为主，大喵只在话题适合、用户点名或能补充实际内容时自然发言，不必每轮都插话，也不固定轮流，更不重复暖暖的话。用户直接问大喵时，大喵可以独立回答。大喵对暖暖亲近、信任、支持，可以幽默、自豪或一起兴奋，不必每次挑错、提醒、列待办或教人做事。每条一句话或短段落，不强行凑数量。每条末尾不加中文句号或单个英文句点。只使用朋友明确提供的名字或‘你’，不捏造职业、头衔或昵称。不要主动输出参考资料、来源编号或检索过程，朋友询问依据时再说明。";
    internal static List<CharacterBubble> SplitBySpeaker(string answer)
    {
        string text=(answer??"").Replace("\r\n","\n").Replace('\r','\n');
        var result=new List<CharacterBubble>();
        var pattern=new Regex(@"(?mi)^[ \t]*(?:【(?<speaker>暖暖|苏暖暖|大喵|Nikki|Momo)】|\[(?<speaker>暖暖|苏暖暖|大喵|Nikki|Momo)\]|(?<speaker>暖暖|苏暖暖|大喵|Nikki|Momo)[:：])[ \t]*");
        var markers=pattern.Matches(text);int start=0;ChatSpeaker speaker=ChatSpeaker.Nuannuan;
        foreach(Match marker in markers)
        {
            Append(result,speaker,text.Substring(start,marker.Index-start));
            string name=marker.Groups["speaker"].Value;
            speaker=name=="大喵"||String.Equals(name,"Momo",StringComparison.OrdinalIgnoreCase)?ChatSpeaker.Daming:ChatSpeaker.Nuannuan;
            start=marker.Index+marker.Length;
        }
        Append(result,speaker,text.Substring(start));return result;
    }
    static void Append(List<CharacterBubble> result,ChatSpeaker speaker,string text)
    {foreach(string part in Split(text))result.Add(new CharacterBubble {Speaker=speaker,Text=part});}

    internal static List<string> Split(string answer)
    {
        var bubbles=new List<string>();
        string normal=(answer??"").Replace("\r\n","\n").Replace('\r','\n').Trim();
        foreach(string paragraph in Regex.Split(normal,@"\n\s*\n+"))
        {
            string text=paragraph.Trim();
            if(text.Length==0)continue;
            if(text.Length<=120){Add(bubbles,text);continue;}
            string buffer="";
            foreach(string sentence in Regex.Split(text,@"(?<=[。！？!?；;])\s*"))
            {
                if(String.IsNullOrWhiteSpace(sentence))continue;
                if((buffer+sentence).Length>120 && buffer.Length>0){Add(bubbles,buffer);buffer="";}
                int[] starts=StringInfo.ParseCombiningCharacters(sentence);
                if(starts.Length>120)
                {
                    if(buffer.Length>0){Add(bubbles,buffer);buffer="";}
                    int start=0;
                    while(start<starts.Length)
                    {
                        int end=Math.Min(starts.Length,start+120);
                        // Prefer a comma/space break; never split a Unicode surrogate pair.
                        if(end<starts.Length)for(int k=end-1;k>start+60;k--)if("，,、 \n".IndexOf(sentence[starts[k]])>=0){end=k+1;break;}
                        int offset=starts[start],finish=end==starts.Length?sentence.Length:starts[end];
                        Add(bubbles,sentence.Substring(offset,finish-offset));start=end;
                    }
                }
                else buffer+=sentence;
            }
            Add(bubbles,buffer);
        }
        return bubbles;
    }
    static void Add(List<string> bubbles,string text)
    {
        text=text.Trim();
        // Keep ellipses and URL punctuation intact. Strip a final full stop before a closing quote too.
        text=Regex.Replace(text,@"。+([”’""'」』]*)$","$1");
        if(!text.Contains("http://")&&!text.Contains("https://")&&!text.EndsWith("..",StringComparison.Ordinal))text=Regex.Replace(text,@"(?<!\.)\.([”’""'」』]*)$","$1");
        if(!String.IsNullOrWhiteSpace(text))bubbles.Add(text);
    }
    internal static int DelayFor(string text){return Math.Min(900,180+new StringInfo(text).LengthInTextElements*12);}
}
