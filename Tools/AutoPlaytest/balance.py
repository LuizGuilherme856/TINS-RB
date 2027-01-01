"""Offline Auto Playtest analyzer. Python >= 3.10, standard library only."""
from collections import defaultdict, Counter
from pathlib import Path
from itertools import combinations
import argparse
import csv
import json
import math
import statistics as stats

VALID = {'Win', 'Loss', 'Timeout'}
METRICS = ('win', 'seconds', 'progress', 'dps', 'peak', 'efficiency', 'score', 'income', 'danger', 'stationary',
           'kills', 'received', 'cost', 'precision', 'bossLoss', 'fitness', 'rate', 'managedMB', 'allocatedMB')
CONDITIONS = ('version','profile','difficulty','mission','start','initialSouls','objective')
DEFAULTS = dict(minSample=30,winGap=.15,requiredRate=.85,competitiveGap=.1,mortalitySpike=.15,synergy=.15,
                minIncome=5,highDamage=100,lowRiskSeconds=3,flashPerMinute=60,bossSeconds=4,highIncome=1500,stationaryWin=.8)

def groups(items, key):
    out = defaultdict(list)
    for item in items:
        out[key(item)].append(item)
    return out

def condition(r):
    return tuple(r.get(k) for k in CONDITIONS)

def identity(r):
    return ' / '.join(str(v) for v in (*condition(r),r['strategy'],r['experiment']))

def mean(a):
    return stats.fmean(a) if a else 0.

def quantile(a, p):
    i = p*(len(a)-1)
    lo = int(i)
    return a[lo] + (a[min(len(a)-1,lo+1)]-a[lo])*(i-lo)

def wilson(k,n):
    if not n:
        return [0.,1.]
    z=1.959964
    p=k/n
    d=1+z*z/n
    c=(p+z*z/(2*n))/d
    h=z*math.sqrt(p*(1-p)/n+z*z/(4*n*n))/d
    return [max(0,c-h),min(1,c+h)]

def describe(values, binary=False):
    a=sorted(v for v in values if v is not None and math.isfinite(v))
    n=len(a)
    if not n:
        return dict(n=0)
    m=mean(a)
    var=stats.variance(a) if n>1 else 0
    sd=math.sqrt(var)
    # Conservative t critical at the lower df boundary. Report unavailable for n=1.
    crit=next(t for df,t in [(120,1.98),(60,2.001),(30,2.043),(20,2.087),(15,2.132),(10,2.229),
                             (8,2.307),(6,2.447),(5,2.571),(4,2.777),(3,3.183),(2,4.303),(1,12.707),(0,0)] if n-1>=df)
    h=crit*sd/math.sqrt(n)
    ci=wilson(sum(a),n) if binary else [m-h,m+h] if n>1 else None
    return dict(n=n,mean=m,median=stats.median(a),sd=sd,variance=var,p05=quantile(a,.05),
                p25=quantile(a,.25),p75=quantile(a,.75),p95=quantile(a,.95),ci=ci)

def diff(a,b):
    """Independent, descriptive difference A minus B and standardized Hedges g."""
    delta=mean(a)-mean(b)
    dof=len(a)+len(b)-2
    if min(len(a),len(b))<2:
        return dict(delta=delta,n=[len(a),len(b)],ci=None,g=None)
    va,vb=stats.variance(a),stats.variance(b)
    sd=math.sqrt(((len(a)-1)*va+(len(b)-1)*vb)/dof)
    # Newcombe's Wilson-score contrast for binary observations, including zero-event arms.
    if all(x in (0,1) for x in a+b):
        lo,hi=wilson(sum(a),len(a));low,high=wilson(sum(b),len(b))
        interval=[delta-math.hypot(mean(a)-lo,high-mean(b)),delta+math.hypot(hi-mean(a),mean(b)-low)]
    else:
        h=1.96*math.sqrt(va/len(a)+vb/len(b))
        interval=[delta-h,delta+h]
    return dict(delta=delta,n=[len(a),len(b)],ci=interval,
                g=delta/sd*(1-3/(4*dof-1)) if sd else None)

def derive(r):
    r['win']=int(r['outcome']=='Win')
    r['precision']=r['hits']/r['shots'] if r['shots'] else None
    r['bossLoss']=int(r['outcome']=='Loss' and r['bossKills']==0) if r['bosses'] else None
    r['skills']=[s.split('=')[0] for s in r['build'].split('|')[0].split(',') if s]
    r['key']=r['experiment']+'/'+r['id']
    return r

def interactions(rows, limits):
    """A paired 2x2 difference in differences. Only a predeclared metric can confirm."""
    arms=['none','A','B','AB']
    valid=[r for r in rows if r['pair'] and r['outcome'] in VALID]
    result=[]
    for key,data in groups(valid,lambda r:(r['experiment'],condition(r),r['pair'])).items():
        splits=groups(data,lambda r:r['partition'])
        discovered={r['seed'] for r in splits['discovery']}
        held={r['seed'] for r in splits['validation']}
        overlap=bool(discovered & held)
        for metric in ['fitness','win','dps','progress','income']:
            evidence={}
            for split in ['discovery','validation']:
                diffs=[]; base=[]; normalized=[]; dropped=0
                for _,bucket in groups(splits[split],lambda r:r['seed']).items():
                    a={r['group']:r for r in bucket}
                    if len(bucket)!=4 or set(a)!=set(arms) or len({r['scene'] for r in bucket})!=1:
                        dropped+=1
                        continue
                    v=[a[g][metric] for g in arms]
                    diffs.append(v[3]-v[1]-v[2]+v[0])
                    base.append(v[0])
                    normalized.append(v)
                d=describe(diffs)
                d.update(dropped=dropped,means=[mean(list(c)) for c in zip(*normalized)],
                         relative=mean(diffs)/abs(mean(base)) if mean(base) else None)
                if d['n']>1:
                    d['dz']=d['mean']/d['sd'] if d['sd'] else None
                evidence[split]=d
            first,second=evidence.values()
            enough=min(first['n'],second['n'])>=limits['minSample']
            def strong(d):
                return d.get('ci') and (d['ci'][0]>0 or d['ci'][1]<0) and abs(d['mean'])>=limits['synergy']
            confirmed=(metric=='fitness' and enough and not overlap and strong(first) and strong(second)
                       and first['mean']*second['mean']>0)
            state='Confirmado' if confirmed else 'Seeds sobrepostas' if overlap else 'Exploratório' if enough else 'Amostra insuficiente'
            result.append(dict(experiment=key[0],context=identity(data[0]),pair=key[2],metric=metric,state=state,**evidence))
    return result

def alert(dest,name,group,metric,evidence,minimum):
    n=len(group)
    dest.append(dict(label=name,context=identity(group[0]),n=n,metric=metric,evidence=evidence,
                     state='Amostra insuficiente' if n<minimum else 'Exploratório'))

def analyze(rows,limits):
    alerts=[]; skills=[]; builds=[]; co=[]; summary=[]; overTime=[]
    good=[r for r in rows if r['outcome'] in VALID and r['partition']!='replay']
    minimum=limits['minSample']
    for _,data in groups(good,identity).items():
        ctx=identity(data[0])
        summ={key:describe([r[key] for r in data],key in ('win','bossLoss')) for key in METRICS}
        summary.append(dict(context=ctx,metrics=summ))
        choices=Counter(); offered=Counter()
        for r in data:
            for p in r['purchases']:
                offered.update(set(p['available']));choices[p['id']]+=1
        # Compare starting builds only. Cards acquired mid-run have a separate exposure rate.
        sets=[set(r['skills']) for r in data]
        for name,n in offered.items():
            cost=mean([p['souls']+p['materials']*r['materialValue'] for r in data for p in r['purchases'] if p['id']==name])
            treated=[r for r,s in zip(data,sets) if name in s]
            controls=[r for r,s in zip(data,sets) if name not in s]
            delta=None
            if treated and controls and not name.startswith('card/'):
                low,high=quantile(sorted(r['cost'] for r in treated),.1),quantile(sorted(r['cost'] for r in treated),.9)
                near=[r for r in controls if low*.85<=r['cost']<=high*1.15]
                if near:
                    delta=diff([r['win'] for r in treated],[r['win'] for r in near])
                    if abs(delta['delta'])>=limits['winGap']:
                        problem='Acima dos pares' if delta['delta']>0 else 'Baixo retorno em custo semelhante'
                        alert(alerts,problem+' • '+name,treated+near,'Δ vitória',delta,minimum)
                        if min(delta['n'])<minimum:alerts[-1]['state']='Amostra insuficiente'
            rate=choices[name]/n
            if rate>=limits['requiredRate'] and choices[name] and not name.startswith('card/') and data[0]['strategy']!='Fixed':
                alert(alerts,'Escolha quase obrigatória • '+name,data,'Escolhas / ofertas',
                      dict(value=rate,ci=wilson(choices[name],n),n=n),minimum)
                if n<minimum: alerts[-1]['state']='Amostra insuficiente'
            skills.append(dict(context=ctx,name=name,offered=n,chosen=choices[name],pick=rate,
                               ci=wilson(choices[name],n),cost=cost,effect=delta))
        counts=Counter(x for s in sets for x in s)
        for a,b in combinations(sorted(counts),2):
            both=sum(a in s and b in s for s in sets)
            den=counts[a]*counts[b]*(len(data)-counts[a])*(len(data)-counts[b])
            if den:
                co.append(dict(context=ctx,a=a,b=b,n=len(data),both=both,
                               phi=(both*len(data)-counts[a]*counts[b])/math.sqrt(den)))
        local=[]
        for build,part in groups(data,lambda r:r['build']).items():
            details={k:mean([r[k] for r in part]) for k in ['win','score','seconds','dps','cost','fitness','income','danger','efficiency']}
            item=dict(context=ctx,build=build,n=len(part),ci=wilson(sum(r['win'] for r in part),len(part)),
                      delta=details['win']-summ['win']['mean'],**details)
            local.append(item)
            if item['win']>=limits['requiredRate'] and item['delta']>limits['winGap']:
                alert(alerts,'Build dominante • '+build,part,'Vitória',dict(value=item['win'],ci=item['ci']),minimum)
            if item['danger']<=limits['lowRiskSeconds'] and item['win']>=limits['requiredRate']:
                alert(alerts,'Baixa exposição e alto retorno • '+build,part,'Vitória',dict(value=item['win'],ci=item['ci']),minimum)
            if item['dps']>=limits['highDamage']:
                alert(alerts,'Dano extremo • '+build,part,'DPS',describe([r['dps'] for r in part]),minimum)
            # These are leads for inspection, never proof of an exploit.
            for label,key,values,limit,below in [
                ('Vitória quase imóvel','Fração parada',[r['stationary']/max(.01,r['seconds']) for r in part if r['win']],limits['stationaryWin'],False),
                ('Verificar recargas e ativações','Flash por minuto',[60*r['flashes']/r['seconds'] for r in part if 'flashes' in r and r['seconds']>=10],limits['flashPerMinute'],False),
                ('Chefe abatido muito rápido','Segundos até abate',[b['sum']/b['n'] for r in part for b in r.get('defeated',[]) if b['name'].startswith('boss/') and b['n']],limits['bossSeconds'],True),
                ('Recurso extremo','Valor por minuto',[r['income'] for r in part],limits['highIncome'],False)]:
                if values and (mean(values)<=limit if below else mean(values)>=limit):
                    alert(alerts,label+' • '+build,part,key,describe(values),minimum)
                    alerts[-1]['n']=len(values)
                    if len(values)<minimum:alerts[-1]['state']='Amostra insuficiente'
            if item['score']>summ['score']['mean'] and item['delta']<-limits['winGap']:
                alert(alerts,'Pontuação alta com poucas vitórias • '+build,part,'Vitória',dict(value=item['win'],ci=item['ci']),minimum)
        # Max victory and DPS, min investment. Scan the non-dominated frontier only.
        front=[]
        for b in sorted(local,key=lambda b:(-b['win'],-b['dps'],b['cost'])):
            if not any(a['dps']>=b['dps'] and a['cost']<=b['cost'] and
                       (a['win'],a['dps'],a['cost'])!=(b['win'],b['dps'],b['cost']) for a in front):
                front.append(b)
        for b in front:b['pareto']=True
        builds.extend(local)
        if summ['income']['median']<limits['minIncome']:
            alert(alerts,'Fluxo de recursos baixo',data,'Valor por minuto',summ['income'],minimum)
        if summ['progress']['median']<limits['winGap']:
            alert(alerts,'Pouco avanço no objetivo',data,'Progresso',summ['progress'],minimum)
        previous=0
        for minute in range(1,math.ceil(max(r['seconds'] for r in data)/60)+1):
            atRisk=[r for r in data if r['seconds']>60*(minute-1)]
            deaths=sum(r['outcome']=='Loss' and r['seconds']<=minute*60 for r in atRisk)
            q=deaths/len(atRisk)
            hazard=dict(minute=minute,n=len(atRisk),deaths=deaths,value=q,ci=wilson(deaths,len(atRisk)))
            overTime.append(dict(context=ctx,**hazard))
            if q-previous>limits['mortalitySpike']:
                alert(alerts,f'Mortalidade no minuto {minute}',atRisk,'Risco condicional',hazard,minimum)
            previous=q
    checks=interactions(rows,limits)
    for row in checks:
        if row['metric']=='fitness' and row['validation'].get('n') and abs(row['validation']['mean'])>=limits['synergy']:
            label='Sinergia positiva' if row['validation']['mean']>0 else 'Interação negativa'
            alerts.append(dict(label=label+' • '+row['pair'],context=row['context'],n=row['validation']['n']*4,
                               metric='Interação na função objetivo',evidence=row['validation'],state=row['state']))
    return dict(summary=summary,alerts=alerts,skills=skills,builds=builds,association=co,hazard=overTime,checks=checks)


def compare(rows,limits):
    result=[]
    # Same profiles, arm, planet, budget, base seed stream and bot configuration. Keep unpaired
    # rows available for exploration without declaring a regression.
    good=[r for r in rows if r['outcome'] in VALID and r['partition']!='replay']
    for key,data in groups(good,lambda r:condition(r)[1:]+(r['strategy'],r['group'],r['protocol'])).items():
        versions=groups(data,lambda r:r['version'])
        for a,b in combinations(versions,2):
            def match(r):
                return r['seed'],r['sequenceStep'],r['partition'],r['scene']
            x=groups(versions[a],match);y=groups(versions[b],match)
            links=[(x[k][0],y[k][0]) for k in x.keys() & y.keys() if len(x[k])==len(y[k])==1]
            def diversity(batch):
                scores=[mean([r['win'] for r in items]) for items in groups(batch,lambda r:r['build']).values()]
                return sum(v>=max(scores)-limits['competitiveGap'] for v in scores)
            for metric in ['win','seconds','progress','dps','income','bossLoss','competitive']:
                def avg(batch):
                    values=[r[metric] for r in batch if r[metric] is not None]
                    return mean(values) if values else None
                if metric=='competitive':
                    left,right=map(diversity,[versions[a],versions[b]])
                    d={'n':0}
                else:
                    left,right=map(avg,[versions[a],versions[b]])
                    d=describe([j[metric]-i[metric] for i,j in links if i[metric]!=None and j[metric]!=None])
                result.append(dict(previous=a,current=b,context=' / '.join(map(str,key[:-1])),
                                   metric=metric,left=left,right=right,paired=d))
    return result

def csv_dump(path, rows):
    if not rows:return
    names=list(dict.fromkeys(key for row in rows for key in row))
    def cell(x):
        if isinstance(x,(dict,list)):
            return json.dumps(x,ensure_ascii=False,separators=(',',':'))
        if isinstance(x,str) and x.lstrip().startswith(('=','+','-','@')):return "'"+x
        return x
    with path.open('w',encoding='utf-8-sig',newline='') as f:
        w=csv.DictWriter(f,names)
        w.writeheader()
        for row in rows:w.writerow({k:cell(v) for k,v in row.items()})

def read(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))

def run(folders, dest=None, thresholds=None):
    dest=dest or folders[0]
    dest.mkdir(parents=True,exist_ok=True)
    limits=DEFAULTS.copy()
    default=folders[0]/'thresholds.json'
    if thresholds or default.exists():limits.update(read(thresholds or default))
    rows=[]
    for folder in folders:
        weights=folder/'weights.json'
        value=read(weights).get('materialValue',10) if weights.exists() else 10
        preset=read(folder/'preset.json')
        params=[preset.get(k) for k in ['maxDuration','sequenceLength','fixedBuild','pair','materials','purchaseLimit']]
        for config in ['pilot.json','weights.json']:
            if (folder/config).exists():params.append(read(folder/config))
        with (folder/'runs.jsonl').open(encoding='utf-8-sig') as f:
            for i,line in enumerate(f):
                if not line.strip():continue
                r=derive(json.loads(line))
                r['protocol']=json.dumps([params,r['driver'],value],sort_keys=True)
                r['materialValue']=value
                r['ticket']=str((folder/'runs'/(r['id']+'.json')).resolve())
                rows.append(r)
    if not rows:raise ValueError('Nenhuma partida concluída')
    report=analyze(rows,limits)
    report['comparison']=compare(rows,limits)
    report['limits']=limits
    for r in rows:r.pop('protocol')
    for name in ['skills','builds','checks','association','comparison','alerts','hazard']:
        csv_dump(dest/(name+'.csv'),report[name])
    csv_dump(dest/'metrics.csv',[dict(context=s['context'],metric=k,**v) for s in report['summary'] for k,v in s['metrics'].items()])
    csv_dump(dest/'trials.csv',rows)
    csv_dump(dest/'choices.csv',[dict(run=r['key'],**p) for r in rows for p in r['purchases']])
    (dest/'analysis.json').write_text(json.dumps(report,ensure_ascii=False,allow_nan=False),encoding='utf-8')
    lines=['# TINS • Auto Playtest','',f'{len(rows)} partidas · {len(set(r["build"] for r in rows))} builds iniciais.',
           '','|Resultado|Quantidade|','|---|---:|']
    lines.extend(f'|{k}|{n}|' for k,n in Counter(r['outcome'] for r in rows).items())
    lines.extend(['','## Métricas por condição','',
                  '|Versão / Perfil / Dificuldade / Missão / Início / Almas / Objetivo / Estratégia / Experimento|n|Vitórias e IC 95%|Tempo médio|DPS|',
                  '|---|---:|---:|---:|---:|'])
    for s in report['summary']:
        m=s['metrics'];w=m['win'];lo,hi=w['ci']
        lines.append(f'|{s["context"]}|{w["n"]}|{w["mean"]:.1%} [{lo:.1%}, {hi:.1%}]|{m["seconds"]["mean"]:.1f} s|{m["dps"]["mean"]:.2f}|')
    if report['comparison']:
        lines+=['','## Comparação por versão','','|Condição|Métrica|Anterior|Atual|Pares|Diferença média e IC 95%|',
                '|---|---|---|---|---:|---|']
        def fmt(x):return f'{x:.3f}' if x is not None else '–'
        for a in report['comparison']:
            d=a['paired']
            interval=' … '.join(map(fmt,d.get('ci') or []))
            lines.append(f"|{a['context']}|{a['metric']}|{a['previous']} {fmt(a['left'])}|{a['current']} {fmt(a['right'])}|"
                         f"{d['n']}|{fmt(d.get('mean'))} {interval}|")
    lines+=['','## Investigações','',
            'Limites de tempo contam como tentativas sem vitória. Falhas técnicas, cancelamentos e replays ficam fora dos indicadores.',
            'IC de Wilson para proporções e t para médias. A seleção de builds e as repetições da mesma seed podem correlacionar os resultados. As comparações observacionais são exploratórias.',
            'Confirmação exige o contraste da função objetivo pré-definida, replicado em blocos completos de quatro partidas com seeds reservadas. Ao testar muitos pares, corrija para comparações múltiplas antes de decidir.','']
    for item in report['alerts']:
        evidence=json.dumps(item['evidence'],ensure_ascii=False)
        lines.append(f'- **{item["state"]}** · {item["label"]} · {item["context"]} · n={item["n"]} · {item["metric"]} {evidence}')
    if not report['alerts']:lines.append('Nenhum limite acionado nesta amostra.')
    (dest/'report.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
    template=Path(__file__).with_name('dashboard.html').read_text(encoding='utf-8-sig')
    # No web server or remote scripts. Escape the JSON even for untrusted build labels.
    payload=json.dumps(dict(rows=rows,**report),ensure_ascii=False,allow_nan=False,separators=(',',':')).replace('<','\\u003c')
    (dest/'dashboard.html').write_text(template.replace('__PAYLOAD__',payload),encoding='utf-8')
    return report

if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('folders',type=Path,nargs='+')
    p.add_argument('--out',type=Path)
    p.add_argument('--thresholds',type=Path)
    a=p.parse_args()
    run(a.folders,a.out,a.thresholds)

