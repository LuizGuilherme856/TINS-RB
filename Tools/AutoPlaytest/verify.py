"""Integrity, speed and stability checks. Pass a 1x reference first, one experiment per speed."""
import argparse
import json
import math
from collections import defaultdict
from pathlib import Path
from balance import describe, csv_dump, derive

def check(folder):
    trials=[]
    for line in (folder/'runs.jsonl').read_text(encoding='utf-8-sig').splitlines():
        r=derive(json.loads(line))
        assert r['index']==len(trials),r['id']
        base=folder/'runs'/r['id']
        ticket=json.loads(base.with_suffix('.json').read_text(encoding='utf-8-sig'))
        assert ticket['seed']==r['seed'] and ticket['scene']==r['scene']
        assert r['hits']<=r['shots'] and r['seconds']>=0 and r['damage']>=0
        assert all(p['id'] in p['available'] for p in r['purchases'])
        assert r['spent']==sum(p['souls'] for p in r['purchases'])
        assert r['left']>=0 and r['spentMaterials']==sum(p['materials'] for p in r['purchases'])
        if ticket['preset']['detail']:
            hits=set()
            damage=shot=kill=wounds=flashes=0
            stamp=-1
            last=-1; cooldown=0; weapon=None
            with base.with_suffix('.events.jsonl').open(encoding='utf-8-sig') as f:
                for raw in f:
                    e=json.loads(raw)
                    assert stamp<=e['t']
                    stamp=e['t']
                    if e['type']=='damage':
                        damage+=e['value']
                        if e['shot']:hits.add(e['shot'])
                    if e['type']=='wound':wounds+=e['value']
                    if e['type']=='shot':
                        shot+=1
                        assert shot==e['shot'] and e['t']>last
                        if weapon==e['source']:
                            # A held trigger may fire in Update or via an input edge at the other end of the frame.
                            assert e['t']-last+1/60+.001>=cooldown,(r['key'],e,round(last,4),cooldown)
                        last=e['t'];weapon=e['source'];cooldown=e['value']
                    if e['type']=='flash':
                        flashes+=1
                        assert e['value']>=0
                    if e['type'] in ['kill','bossKill']:kill+=1
                assert e['type']=='end' and flashes==r.get('flashes',flashes)
            assert (shot,len(hits),kill,wounds)==(r['shots'],r['hits'],r['kills'],r['received']),r['key']
            assert math.isclose(damage,r['damage'],rel_tol=1e-4,abs_tol=.001)
        trials.append(r)
    assert trials
    return trials

def compare_speeds(folders):
    aggregate=[];ref=None
    for folder in folders:
        rows=check(folder)
        trials={(r['seed'],r['profile'],r['mission'],r['scene'],r['build'],r['difficulty']):r for r in rows
                if r['outcome'] in ('Loss','Win','Timeout')}
        if ref is None:ref=trials
        paired=sorted(ref.keys()&trials.keys())
        for metric in ('rate','win','progress','kills','dps','shots','stationary','reaction','seconds','allocatedMB','managedMB'):
            values=[trials[k][metric] for k in paired]
            d=describe(values)
            effect=describe([trials[k][metric]-ref[k][metric] for k in paired])
            aggregate.append(dict(folder=folder.name,requested=rows[0]['requested'],metric=metric,
                                  n=len(values),mean=d.get('mean'),sd=d.get('sd'),delta=effect.get('mean'),
                                  pairedCI=effect.get('ci'),technical=sum(r['outcome']=='Technical' for r in rows)))
    return aggregate

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('folders',type=Path,nargs='+')
    parser.add_argument('--out',type=Path)
    args=parser.parse_args()
    if args.out:
        csv_dump(args.out,compare_speeds(args.folders))
    else:
        for folder in args.folders:
            rows=check(folder)
            print(folder,len(rows),'OK')

