"""Run with python -m unittest discover -s Tools/AutoPlaytest."""
import math
import unittest
from balance import describe, interactions, diff, DEFAULTS, compare

def sample(phase,seed,group,value,version='one'):
    data=dict(profile='Expert',difficulty='Normal',mission='nivora:1',objective='Damage',initialSouls=500,start='Budget',
              scene='Floor',version=version,group=group,experiment='a',pair='speed,gun-damage',seed=seed,
              strategy='Fixed',partition=phase,outcome='Loss',fitness=value,win=0,dps=value*10,progress=value,income=0.,
              bossLoss=None,seconds=12.,sequenceStep=0,build='x',protocol='one')
    return data

class AnalysisTests(unittest.TestCase):
    def test_interaction(self):
        rows=[sample(phase,seed,arm,n) for phase,keys in [('discovery',range(40)),('validation',range(100,140))]
              for seed in keys for arm,n in zip(['none','A','B','AB'],[.10,.2,.3,.8])]
        primary=interactions(rows,DEFAULTS)[0]
        self.assertEqual(primary['state'],'Confirmado')
        self.assertAlmostEqual(primary['validation']['mean'],.4)
        self.assertEqual(interactions(rows[:80],DEFAULTS)[0]['state'],'Amostra insuficiente')
        for r in rows[160:]:r['seed']-=100
        self.assertEqual(interactions(rows,DEFAULTS)[0]['state'],'Seeds sobrepostas')
        rows[-1]['outcome']='Technical'
        self.assertEqual(interactions(rows,DEFAULTS)[0]['validation']['n'],39)
    def test_statistics(self):
        d=describe([1,2,3,4,5,None])
        self.assertEqual(d['mean'],3)
        self.assertEqual(d['variance'],2.5)
        self.assertEqual(d['p25'],2)
        self.assertLess(d['ci'][0],3)
        self.assertGreater(describe([0]*10,True)['ci'][1],.2)
        self.assertAlmostEqual(diff([1,2],[2,3])['delta'],-1)
    def test_compare_same_seed(self):
        a=[sample('sample',1,'A',.2),sample('sample',1,'A',.4,'two'),sample('sample',2,'A',.9,'two')]
        result=next(x for x in compare(a,DEFAULTS) if x['metric']=='dps')
        self.assertEqual(result['paired']['n'],1)
        self.assertAlmostEqual(result['paired']['mean'],2)
        a[-1]['seed']=1
        self.assertEqual(compare(a,DEFAULTS)[0]['paired']['n'],0)

if __name__=='__main__':unittest.main()
