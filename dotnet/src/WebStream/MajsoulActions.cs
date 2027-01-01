using System.Collections.Immutable;
using System.Text.Json;
using MahjongCodex.Domain;

namespace MahjongCodex.WebStream;

// Input is the presentation layer's already decoded action, never an account or wire message.
// The projected MJAI events follow the four-seat Akagi 3.10 bridge conventions.
public sealed class MajsoulActions
{
    int? self, declaration, revealed;
    readonly List<string> indicators=[];
    readonly Dictionary<(int,string),string[]> pons=[];
    long sequence, action;
    bool open, ended, faulted;

    static string Tile(string value) => value switch
    {
        [>= '1' and <= '7','z'] => "ESWNPFC"[value[0]-'1'].ToString(),
        ['0','m' or 'p' or 's'] => "5"+value[1]+"r",
        [>= '1' and <= '9','m' or 'p' or 's'] => value,
        _ => throw new InvalidDataException("tile")
    };

    static void Check(bool valid)
    {
        if (!valid) throw new InvalidDataException("action_order");
    }

    public ImmutableArray<WebRow> Convert(JsonElement input,TimeSpan seen)
    {
        Check(!faulted && !ended);
        faulted=true;
        var rows=ImmutableArray.CreateBuilder<WebRow>();
        void Emit(object evt)
        {
            var data=JsonSerializer.SerializeToUtf8Bytes(new {kind="mjai_event",ts_ms=++sequence,@event=evt});
            var projected=Projection.Parse(data,ref self) ?? throw new InvalidDataException("event");
            rows.Add(new(RowKind.MjaiEvent,1,sequence,seen,true,projected.Data));
        }
        int N(string key)=>input.GetProperty(key).GetInt32();
        string T(string key)=>Tile(input.GetProperty(key).GetString()!);
        bool B(string key)=>input.TryGetProperty(key,out var flag) && flag.GetBoolean();
        string[] Tiles(string key)=>input.GetProperty(key).EnumerateArray().Select(t=>Tile(t.GetString()!)).ToArray();
        Check(input.GetProperty("n").GetInt64()==++action && action<=20000);
        var name=input.GetProperty("name").GetString();
        var actor=input.TryGetProperty("seat",out var seat)?seat.GetInt32():-1;
        var doras=input.TryGetProperty("doras",out _)?Tiles("doras"):[];
        if (name=="NewRound")
        {
            Check(!open && N("self") is >=0 and <4);
            if (self==null) Emit(new {type="start_game",id=N("self")});
            else Check(N("chang")!=0 || N("ju")!=0 || N("ben")!=0);
            Check(self==N("self"));
            int dealer=N("ju");
            var hand=Tiles("tiles");
            Check(hand.Length==(dealer==self?14:13) && doras.Length==1 && N("chang") is >=0 and <4);
            var hands=Enumerable.Range(0,4).Select(i=>i==self ? hand[..13] : Enumerable.Repeat("?",13).ToArray());
            Emit(new {type="start_kyoku",bakaze="ESWN"[N("chang")].ToString(),kyoku=dealer+1,oya=dealer,
                honba=N("ben"),kyotaku=N("liqibang"),scores=input.GetProperty("scores"),dora_marker=doras[0],tehais=hands});
            Emit(new {type="tsumo",actor=dealer,pai=dealer==self?hand[13]:"?"});
            open=true;
            indicators.Clear();
            indicators.Add(doras[0]);
            pons.Clear();
            declaration=revealed=null;
        }
        else if(name=="GameEnd")
        {
            Check(!open && self!=null);
            Emit(new {type="end_game"});
            ended=true;
        }
        else
        {
            Check(open);
            if(declaration is int r && name!="Hule")
                Emit(new {type="reach_accepted",actor=r});
            declaration=null;
            void Dora()
            {
                if(doras.Length==0) return;
                Check(doras.Length<=5 && doras.Take(indicators.Count).SequenceEqual(indicators));
                foreach(var d in doras.Skip(indicators.Count))
                {
                    indicators.Add(d);
                    Emit(new {type="dora",dora_marker=d});
                }
            }
            if(name!="AnGangAddGang") Dora();
            switch(name)
            {
                case "DealTile":
                    Emit(new {type="tsumo",actor,pai=actor==self?T("tile"):"?"});
                    break;
                case "DiscardTile":
                    if(B("is_liqi") || B("is_wliqi"))
                    {
                        Emit(new {type="reach",actor});
                        declaration=actor;
                    }
                    revealed=actor;
                    Emit(new {type="dahai",actor,pai=T("tile"),tsumogiri=B("moqie")});
                    break;
                case "ChiPengGang":
                    var tiles=Tiles("tiles");
                    var from=input.GetProperty("froms").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
                    Check(from.Length==tiles.Length && from.Count(x=>x!=actor)==1);
                    int index=Array.FindIndex(from,x=>x!=actor);
                    Check(revealed==from[index]);
                    string type=N("type") switch {0=>"chi",1=>"pon",2=>"daiminkan",_=>throw new FormatException()};
                    var pai=tiles[index];
                    if(type=="pon") pons.Add((actor,pai.TrimEnd('r')),tiles);
                    Emit(new {type,actor,target=from[index],pai,consumed=tiles.Where((_,i)=>i!=index)});
                    break;
                case "AnGangAddGang":
                    var tile=T("tiles");
                    string key=tile.TrimEnd('r');
                    revealed=actor;
                    if(N("type")==3)
                    {
                        var four=Enumerable.Repeat(key,4).ToArray();
                        if(key[0]=='5') four[0]+="r";
                        Emit(new {type="ankan",actor,consumed=four});
                    }
                    else
                    {
                        Check(N("type")==2);
                        Emit(new {type="kakan",actor,pai=tile,consumed=pons[(actor,key)]});
                    }
                    Dora();
                    break;
                case "Hule":
                    var wins=input.GetProperty("hules");
                    Check(wins.GetArrayLength() is >=1 and <=3);
                    foreach(var win in wins.EnumerateArray())
                    {
                        int winner=win.GetProperty("seat").GetInt32();
                        int target=win.GetProperty("zimo").GetBoolean()?winner:revealed??throw new FormatException();
                        Emit(new {type="hora",actor=winner,target});
                    }
                    Emit(new {type="end_kyoku"});
                    open=false;
                    break;
                case "LiuJu" or "NoTile":
                    Emit(new {type="ryukyoku",reason=name=="NoTile"?"exhaustive":"unknown"});
                    Emit(new {type="end_kyoku"});
                    open=false;
                    break;
                default: throw new InvalidDataException("unknown_action");
            }
        }
        faulted=false;
        return rows.ToImmutable();
    }
}
