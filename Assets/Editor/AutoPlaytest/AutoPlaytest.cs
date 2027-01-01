using NUnit.Framework;
using System;
using System.Reflection;

namespace TINS.Tests
{
    public sealed class AutoPlaytest
    {
        [TestCase("Profiles")]
        [TestCase("Commands")]
        [TestCase("Sandbox")]
        [TestCase("Purchases")]
        [TestCase("OpeningDefense")]
        [TestCase("WeaponBudget")]
        [TestCase("CoverWhileEvading")]
        [TestCase("Optimization")]
        public void Contract(string test)
        {
            var suite=Type.GetType("TINS.Campaign.PlaytestChecks, Assembly-CSharp",true);
            var method=suite.GetMethod(test,BindingFlags.NonPublic|BindingFlags.Static);
            Assert.NotNull(method);
            try { method.Invoke(null,null); }
            catch(TargetInvocationException ex){throw ex.InnerException??ex;}
        }
    }
}
