"""Recompute static demo facts locally from the example hands, with no game input."""
import json
import re
from pathlib import Path
from collections import Counter
from src.mahjong.shanten import calculate

def facts(hand,river):
    known=Counter(hand+river)
    result={}
    for cut in dict.fromkeys(hand):
        left=hand.copy()
        left.remove(cut)
        distance=calculate(left,()).minimum
        effective={}
        for suit in 'mps':
            for i in range(1,10):
                t=str(i)+suit
                if known[t]<4 and calculate(left+[t],()).minimum<distance:
                    effective[t]=4-known[t]
        if known['1z']<4 and calculate(left+['1z'],()).minimum<distance:
            effective['E']=4-known['1z']
        key='E' if cut=='1z' else cut
        if cut in river:
            rank=0
        elif cut=='1z' or int(cut[0]) in (1,2,3,7,8,9) and str(int(cut[0])+(3 if int(cut[0])<=3 else -3))+cut[1] in river:
            rank=1
        elif int(cut[0]) in (4,5,6):
            rank=3
        else:
            rank=2
        result[key]=[distance,effective,rank]
    return result

def datasets(text):
    rows=re.findall(r"局','.',\d+,\d+,'([^']+)'",text)
    rivers=['2m 7p 1z 4s 6m 1p 8s','3p 4m 7m 1z 6p 1s 8s 9p 1p 5s','6m 4p 1m 7p 6s 2s 5p 8p 1z 2m 3s 7s']
    assert len(rows)==len(rivers)==3
    for row,river in zip(rows,rivers):
        hand=row.replace('E','1z').split()
        assert len(hand)==14 and max(Counter(hand+river.split()).values())<=4
        yield facts(hand,river.split())

if __name__=='__main__':
    file=Path(__file__).with_name('index.html')
    text=file.read_text(encoding='utf8')
    payload=json.dumps(list(datasets(text)),separators=(',',':'))
    assert text.count('const data=')==1
    file.write_text(re.sub(r'^const data=.*$', 'const data='+payload,text,flags=re.M),encoding='utf8',newline='\n')
