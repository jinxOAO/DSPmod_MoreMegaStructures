using DSPCore;

namespace MoreMegaStructure
{
    internal static class MmsProfiler
    {
        private const string Root = MoreMegaStructure.GUID + ":cpu";
        private static ProfilerSampleHandle total;
        internal static ProfilerSampleHandle Assembly, Cargo, Science, Warp, Cannon, Render, Search, Attack;

        internal static void Register(ModContext mod)
        {
            ProfilerSampleHandle Entry(string id, string label, string parent = Root) =>
                mod.RegisterProfilerEntry(Root + id, label.Translate(), parent);
            total = Entry("", "PF巨构总览", null);
            Assembly = Entry(".assembly", "PF星际组装厂");
            Cargo = Entry(".cargo", "PF货物输送", Root + ".assembly");
            Science = Entry(".science", "科学枢纽");
            Warp = Entry(".warp", "PF折跃场");
            Cannon = Entry(".cannon", "PF恒星炮");
            Search = Entry(".search", "PF寻敌逻辑", Root + ".cannon");
            Attack = Entry(".attack", "PF攻击逻辑", Root + ".cannon");
            Render = Entry(".render", "PF绘制调用", Root + ".cannon");
        }

        internal static ProfilerSampleHandle.Scope Sample(ProfilerSampleHandle handle) => handle.Sample(total);
        internal static ProfilerSampleHandle.Scope Detail(ProfilerSampleHandle handle) => handle.Sample();
    }
}
