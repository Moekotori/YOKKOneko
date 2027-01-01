namespace YokkoNeko.Import.Skins;

// A separate queue per actor. Live callbacks may target a child, interrupt a
// transition or schedule another command. Time always comes from the snapshot.
internal static class LiveActorTimeline
{
    public const string Code = """
        local methods = {}
        local defaults = {zoomx=1,zoomy=1,r=1,g=1,b=1,alpha=1}
        local function enqueue(s,kind,duration,name)
            local q=s.queue or {}
            if #q>=24 then error("actor queue limit") end
            local start=(q[#q] and q[#q].finish) or s.seconds
            local step={kind=kind,start=start,finish=start+math.max(0,duration),values={},base={},name=name}
            q[#q+1]=step
            s.queue=q
            s.target=step.values
            return s
        end
        function methods:linear(n) return enqueue(self,"linear",n) end
        function methods:accelerate(n) return enqueue(self,"accelerate",n) end
        function methods:decelerate(n) return enqueue(self,"decelerate",n) end
        function methods:sleep(n) return enqueue(self,"sleep",n) end
        function methods:queuecommand(name) return enqueue(self,"command",0,name) end
        function methods:stoptweening()
            self.queue=nil
            self.target=self.props
            return self
        end
        function methods:finishtweening()
            if self.queue then
                for _,step in ipairs(self.queue) do
                    for key,v in pairs(step.values) do self.props[key]=v end
                end
            end
            return self:stoptweening()
        end
        local function advance(s,now)
            local q=s.queue
            for i=1,#q do
                local step=q[1]
                if now<step.finish then
                    if step.kind=="sleep" then return end
                    local t=math.max(0,(now-step.start)/(step.finish-step.start))
                    if step.kind=="accelerate" then t=t*t end
                    if step.kind=="decelerate" then t=t*(2-t) end
                    for key,v in pairs(step.values) do
                        if type(v)=="number" and key~="state" then
                            local from=step.base[key] or s.props[key] or defaults[key] or 0
                            step.base[key]=from
                            s.props[key]=from+(v-from)*t
                        end
                    end
                    return
                end
                for key,v in pairs(step.values) do s.props[key]=v end
                for j=2,#q do q[j-1]=q[j] end
                q[#q]=nil
                if #q==0 then s:stoptweening() end
                if step.name then
                    s:playcommand(step.name)
                    return
                end
            end
        end
        """;
}
