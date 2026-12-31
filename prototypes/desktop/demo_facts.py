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
        result[key]=[distance,effective]
    return result

def datasets(text):
    rows=re.findall(r"局','.',\d+,\d+,'([^']+)'",text)
    tables=json.loads(re.search(r'^const tables=(.*)$', text, flags=re.M)[1])
    rivers=[' '.join(t).replace('E','1z') for t in tables]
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
