namespace YokkoNeko.Import.Skins;

// Trusted receiver methods. These closures are the only bridge between a skin's Lua
// tables and the per-actor output table. No Godot objects are passed into the VM.
internal static class LiveActorApi
{
    public const string Code = """
        local meta = {__index=methods}
        function methods:GetName() return self.name end
        function methods:GetChild(name) return self.named[name] end
        function methods:GetChildren() return self.named end
        function methods:GetParent() return self.parent end
        function methods:SetUpdateFunction(f) self.update=f return self end
        function methods:SetUpdateFunctionInterval(n) self.interval=math.max(0,n) return self end
        function methods:GetEffectDelta() return self.delta end
        function methods:GetSecsIntoEffect() return self.seconds end
        function methods:GetX() return self.props.x or 0 end
        function methods:GetY() return self.props.y or 0 end
        function methods:GetZoom() return self.props.zoomx or 1 end
        function methods:GetZoomX() return self.props.zoomx or 1 end
        function methods:GetZoomY() return self.props.zoomy or 1 end
        function methods:GetRotationZ() return self.props.rotationz or 0 end
        function methods:GetDiffuseAlpha() return self.props.alpha or 1 end
        function methods:GetState() return self.props.state or 0 end
        function methods:xy(x,y) self.target.x=x self.target.y=y return self end
        function methods:addx(n) self.target.x=self:GetX()+n return self end
        function methods:addy(n) self.target.y=self:GetY()+n return self end
        function methods:zoom(n) self.target.zoomx=n self.target.zoomy=n return self end
        function methods:zoomto(w,h) self.target.zoomx=w/64 self.target.zoomy=h/64 return self end
        function methods:zoomtowidth(w) self.target.zoomx=w/64 return self end
        function methods:zoomtoheight(h) self.target.zoomy=h/64 return self end
        function methods:visible(v) self.target.hidden=not v return self end
        function methods:diffuse(r,g,b,a)
            if type(r)=="table" then r,g,b,a=r[1],r[2],r[3],r[4] end
            self.target.r=r self.target.g=g self.target.b=b self.target.alpha=a or 1
            return self
        end
        function methods:diffusealpha(a) self.target.alpha=a return self end
        function methods:setstate(n) self.target.state=n return self end
        for _,k in ipairs({"x","y","zoomx","zoomy","rotationx","rotationy","rotationz"}) do
            local key=k
            methods[key]=function(self,value) self.target[key]=value return self end
        end
        -- Periodic effects are already compiled by the importer.
        for _,k in ipairs({"effectclock","effectperiod","effectoffset","effectmagnitude","effecttiming",
            "effectcolor1","effectcolor2","pulse","wag","bob","spin","bounce","diffuseramp","diffuseblink",
            "diffuseshift","stopeffect","blend","pause","play","animate"}) do
            methods[k]=function(self) return self end
        end
        function methods:playcommand(name,param)
            local f=self.def[name.."Command"]
            if type(f)=="function" then f(self,param) end
            return self
        end
        local function create(t,parent,depth)
            if depth>7 then return end
            local s=setmetatable({def=t,parent=parent,name=t.Name or "",named={},children={},props={},
                delta=0,seconds=0,interval=0,elapsed=0},meta)
            s.target=s.props
            for i=1,32 do
                if not t[i] then break end
                if type(t[i])=="table" then
                    local child=create(t[i],s,depth+1)
                    if child then
                        s.children[i]=child
                        s.named[child.name~="" and child.name or i]=child
                    end
                end
            end
            return s
        end
        local function prepare(s,c)
            s.delta=c.delta s.seconds=c.seconds
            for _,child in pairs(s.children) do prepare(child,c) end
            if s.queue then advance(s,c.seconds) end
            if not s.started then
                s.started=true
                s:playcommand("Init"):playcommand("On")
            end
        end
        local function tick(s,c)
            if c.press then s:playcommand("Press",c.param) end
            if c.lift then s:playcommand("Lift",c.param) end
            if c.holdOn then s:playcommand("HoldingOn",c.param) end
            if c.holdOff then s:playcommand("HoldingOff",c.param) end
            if c.judged then
                s:playcommand(c.grade,c.param):playcommand("Judgment",c.param):playcommand("JudgmentMessage",c.param)
            end
            if c.beatChanged then s:playcommand("BeatCrossedMessage",c.param) end
            if c.comboChanged then s:playcommand("ComboChangedMessage",c.param) end
            s.elapsed=s.elapsed+c.delta
            if s.elapsed>=s.interval then
                if type(s.update)=="function" then s.update(s,s.elapsed) end
                if type(s.def.UpdateCommand)=="function" then s.def.UpdateCommand(s,s.elapsed) end
                s.elapsed=0
            end
            for _,child in pairs(s.children) do tick(child,c) end
        end
        return function(t) return create(t,nil,0) end,
               function(c) prepare(c.root,c) tick(c.root,c) return true end
        """;
}
