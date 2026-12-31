window.view=(()=>{
    let db,canvas,world,scale=1,x=0,y=0,drag,host;
    const root=document.documentElement;
    try{root.dataset.theme=localStorage.theme||"auto"}catch{}
    async function load(){
        db=await new Promise((ok,fail)=>{
            const r=indexedDB.open("ftree",1);
            r.onupgradeneeded=()=>r.result.createObjectStore("trees");
            r.onsuccess=()=>ok(r.result);
            r.onerror=()=>fail(r.error);
        });
        return new Promise((ok,fail)=>{
            const r=db.transaction("trees").objectStore("trees").get("current");
            r.onsuccess=()=>ok(r.result??null);
            r.onerror=()=>fail(r.error);
        });
    }
    function save(json){
        return new Promise((ok,fail)=>{
            const tx=db.transaction("trees","readwrite");
            tx.oncomplete=()=>ok();
            tx.onabort=()=>fail(tx.error);
            tx.objectStore("trees").put(json,"current");
        });
    }
    function download(name,json,ext="json"){
        const a=document.createElement("a");
        a.href=URL.createObjectURL(new Blob([json],{type:ext==="ged"?"text/plain;charset=utf-8":"application/json"}));
        a.download=name+"."+ext;
        a.click();
        setTimeout(()=>URL.revokeObjectURL(a.href),30000);
    }
    let width,height,mutationObserver,resizeObserver;
    function draw(){
        if(!canvas || !canvas.isConnected) return;
        width=canvas.clientWidth; height=canvas.clientHeight;
        world.style.transform='translate('+x+'px,'+y+'px) scale('+scale+')';
        const label=document.querySelector("#scale");
        if(label) label.textContent=Math.round(scale*100)+"%";
    }
    function center(cx,cy){
        x=canvas.clientWidth/2-cx*scale;
        y=canvas.clientHeight/2-cy*scale;
        draw();
    }
    function fit(){
        const cards=[...world.querySelectorAll(".person")];
        if(!cards.length)return;
        const xs=cards.map(c=>c.offsetLeft),ys=cards.map(c=>c.offsetTop);
        const l=Math.min(...xs),r=Math.max(...xs)+192,t=Math.min(...ys),b=Math.max(...ys)+88;
        scale=Math.max(.001,Math.min(1.15,(canvas.clientWidth-48)/(r-l),(canvas.clientHeight-96)/(b-t)));
        center((l+r)/2,(t+b)/2);
    }
    function zoom(factor,u=canvas.clientWidth/2,v=canvas.clientHeight/2){
        const next=Math.max(.001,Math.min(3,scale*factor));
        x=u-(u-x)*next/scale;
        y=v-(v-y)*next/scale;
        scale=next;
        draw();
    }
    const small=matchMedia("(max-width:850px)");
    function readable(id){
        const cards=[...world.querySelectorAll(".person")];
        if(!cards.length)return;
        const active=cards.find(c=>Number(c.dataset.id)===id);
        if(!active && !small.matches && scale>=.5)return;

        const distance=c=>Math.hypot(c.offsetLeft+96,c.offsetTop+44-168);
        const middle=cards.reduce((a,b)=>distance(a)<distance(b)?a:b);
        const focus=active||middle;
        const selected=active?.classList.contains("active");
        scale=Math.max(scale,small.matches || !selected ? .9 : .96);
        // Keep the youngest generation above the controls, leaving space for ancestors.
        const cy=focus.offsetTop+44;
        const bottom=Math.max(...cards.map(c=>c.offsetTop+88));
        const space=Math.max(0,canvas.clientHeight/2-(selected ? 104 : 78));
        center(focus.offsetLeft+96,Math.min(cy,bottom-space/scale));
    }
    function fitNames(){
        for(const label of world.querySelectorAll(".person b")){
            const box=label.parentElement;
            const key=box.textContent+":"+box.clientWidth;
            if(label.dataset.measured===key)continue;
            label.dataset.measured=key;
            label.style.fontSize="";
            let size=16;
            while(box.offsetHeight>74 && size>9) label.style.fontSize=--size+"px";
        }
    }
    small.addEventListener("change",()=>{if(host)host.invokeMethodAsync("ScreenChanged",small.matches);});
    function bind(){
        canvas=document.querySelector("#canvas");
        world=document.querySelector("#world");
        if(!canvas || !world) return;
        mutationObserver?.disconnect();
        const watched=world;
        mutationObserver=new MutationObserver(()=>{
            if(world===watched && watched.isConnected) fitNames();
        });
        mutationObserver.observe(world,{childList:true,subtree:true,characterData:true});
        document.fonts.ready.then(fitNames);
        const touches=new Map();
        let pinch=null,blockClick=false;
        const distance=()=>{
            const [a,b]=touches.values();
            return Math.hypot(a.clientX-b.clientX,a.clientY-b.clientY);
        };
        canvas.addEventListener("click",e=>{
            if(blockClick && e.detail){e.stopImmediatePropagation();blockClick=false;}
        },true);
        canvas.addEventListener("wheel",e=>{
            e.preventDefault();
            const box=canvas.getBoundingClientRect();
            zoom(Math.exp(-e.deltaY*.0015),e.clientX-box.left,e.clientY-box.top);
        },{passive:false});
        canvas.onpointerdown=e=>{
            blockClick=false;
            if(e.button!==0||e.target.closest(".zoom,.empty,.quick"))return;
            const hit=e.target.closest(".person");
            (hit||canvas).setPointerCapture(e.pointerId);
            if(e.pointerType==="touch"){
                touches.set(e.pointerId,e);
                if(touches.size>=2){
                    pinch=distance(); drag=null; blockClick=true; return;
                }
            }
            const card=e.pointerType==="touch" || world.classList.contains("compact-line") ? null : hit;
            drag={id:e.pointerId,card,sx:e.clientX,sy:e.clientY,x,y};
        };
        canvas.onpointermove=e=>{
            if(touches.has(e.pointerId))touches.set(e.pointerId,e);
            if(pinch!==null && touches.size>=2){
                const [a,b]=touches.values(), box=canvas.getBoundingClientRect();
                const next=distance();
                if(pinch && next)zoom(next/pinch,(a.clientX+b.clientX)/2-box.left,(a.clientY+b.clientY)/2-box.top);
                pinch=next;
                return;
            }
            if(drag?.id!==e.pointerId)return;
            const dx=e.clientX-drag.sx,dy=e.clientY-drag.sy;
            if(!drag.moved && Math.hypot(dx,dy)<4)return;
            drag.moved=true; blockClick=true;
            if(drag.card){
                drag.dx=Math.round(dx/scale);
                drag.dy=Math.round(dy/scale);
                drag.card.style.transform='translate('+drag.dx+'px,'+drag.dy+'px)';
            }else{x=drag.x+dx;y=drag.y+dy;draw();}
        };
        canvas.onpointerup=canvas.onpointercancel=e=>{
            touches.delete(e.pointerId);
            if(touches.size<2)pinch=null;
            if(drag?.id!==e.pointerId)return;
            const d=drag;
            drag=null;
            if(d.card&&d.moved){
                d.card.style.transform="";
                if(e.type==="pointerup")host.invokeMethodAsync("Move",Number(d.card.dataset.id),
                    d.card.offsetLeft+96+d.dx,d.card.offsetTop+44+d.dy);
            }
        };
        resizeObserver?.disconnect();
        const measured=canvas;
        resizeObserver=new ResizeObserver(()=>{
            if(canvas!==measured || !measured.isConnected) return;
            x+=(measured.clientWidth-width)/2;
            y+=(measured.clientHeight-height)/2;
            draw();
        });
        resizeObserver.observe(canvas);
    }
    function init(ref,id){
        host=ref;
        const next=document.querySelector("#canvas");
        if(!next) return;
        if(canvas!==next){
            if(!canvas?.isConnected){
                // Reset pan/zoom when the tree canvas is mounted again after another view.
                x=0; y=0;
            }
            bind();
        }
        fitNames(); fit(); readable(id);
    }
    function theme(){
        const dark=root.dataset.theme==="dark" || (root.dataset.theme!=="light"&&matchMedia("(prefers-color-scheme: dark)").matches);
        root.dataset.theme=dark?"light":"dark";
        try{localStorage.theme=root.dataset.theme}catch{}
    }
    function centerCharts(){
        for(const el of document.querySelectorAll(".chart-scroll")){
            el.scrollLeft=el.classList.contains("timeline-scroll")?0:Math.max(0,(el.scrollWidth-el.clientWidth)/2);
        }
    }
    function revealSelected(){
        for(const el of document.querySelectorAll(".family-view [data-selected='true']")){
            const sc=el.closest(".chart-scroll");
            if(!sc) continue;
            const er=el.getBoundingClientRect(), sr=sc.getBoundingClientRect();
            if(er.width===0 || er.height===0) continue;
            const margin=8;
            if(er.left>=sr.left+margin && er.right<=sr.right-margin && er.top>=sr.top+margin && er.bottom<=sr.bottom-margin) continue;
            sc.scrollBy({left:(er.left+er.width/2)-(sr.left+sr.width/2),top:(er.top+er.height/2)-(sr.top+sr.height/2),behavior:"smooth"});
        }
    }
    function presentation(on){ document.body.classList.toggle("presenting",!!on); }
    let tipEl=null;
    function tipNode(){ return tipEl && tipEl.isConnected ? tipEl : (tipEl=document.getElementById("chart-tip")); }
    function hideTip(){ const tip=tipNode(); if(tip) tip.hidden=true; }
    function moveTip(e){
        const target=e.target && e.target.closest ? e.target.closest("[data-tip]") : null;
        const tip=tipNode();
        if(!tip || !target){ hideTip(); return; }
        const text=target.getAttribute("data-tip")||"";
        if(tip.dataset.text!==text){
            tip.dataset.text=text;
            tip.replaceChildren();
            text.split(/\r?\n/).forEach((line,i)=>{
                const node=document.createElement(i===0?"b":"span");
                node.textContent=line;
                tip.appendChild(node);
            });
        }
        tip.hidden=false;
        const box=tip.getBoundingClientRect();
        let left=e.clientX+14, top=e.clientY+14;
        if(left+box.width>innerWidth-8) left=e.clientX-box.width-12;
        if(top+box.height>innerHeight-8) top=e.clientY-box.height-12;
        tip.style.left=Math.max(6,left)+"px";
        tip.style.top=Math.max(6,top)+"px";
    }
    document.addEventListener("pointermove",e=>{ if(e.pointerType!=="touch") moveTip(e); });
    document.addEventListener("pointerdown",e=>{ if(e.pointerType!=="touch") moveTip(e); });
    document.addEventListener("pointerleave",hideTip,true);
    window.addEventListener("scroll",hideTip,true);

    const CHART_PROPS=["fill","fill-opacity","stroke","stroke-width","stroke-dasharray","stroke-opacity","opacity","font-family","font-size","font-weight","font-style","text-anchor","dominant-baseline","paint-order","stroke-linejoin","stop-color","stop-opacity"];
    function chartClone(){
        const svg=document.querySelector(".family-view .chart-svg");
        if(!svg) return null;
        const clone=svg.cloneNode(true);
        const orig=svg.querySelectorAll("*"), copy=clone.querySelectorAll("*");
        for(let i=0;i<orig.length;i++){
            const cs=getComputedStyle(orig[i]), el=copy[i];
            for(const prop of CHART_PROPS){
                const value=cs.getPropertyValue(prop);
                if(value) el.style.setProperty(prop,value);
            }
        }
        const vb=svg.viewBox.baseVal;
        const w=Math.max(1,Math.round(vb.width||svg.clientWidth||1000));
        const h=Math.max(1,Math.round(vb.height||svg.clientHeight||700));
        clone.setAttribute("xmlns","http://www.w3.org/2000/svg");
        clone.setAttribute("width",w); clone.setAttribute("height",h);
        clone.removeAttribute("style"); clone.removeAttribute("class");
        const bg=getComputedStyle(document.body).backgroundColor||"#ffffff";
        const rect=document.createElementNS("http://www.w3.org/2000/svg","rect");
        rect.setAttribute("x",vb.x); rect.setAttribute("y",vb.y);
        rect.setAttribute("width",w); rect.setAttribute("height",h);
        rect.setAttribute("fill",bg);
        clone.insertBefore(rect,clone.firstChild);
        return {text:new XMLSerializer().serializeToString(clone),width:w,height:h};
    }
    function chartName(extension){
        const title=document.querySelector(".view-tabs button.on .tab-full")?.textContent?.trim()||"схема";
        const base=String(chartName.base||"").replace(/[\\/:*?"<>|]+/g,"_").trim()||"Kindred";
        return `${base} — ${title.replace(/[\\/:*?"<>|]+/g,"_")}.${extension}`;
    }
    function chartFile(data,name,end){
        const blob=new Blob([data],{type:end==="svg"?"image/svg+xml;charset=utf-8":"image/png"});
        const url=URL.createObjectURL(blob);
        const a=document.createElement("a");
        a.href=url; a.download=name; a.click();
        setTimeout(()=>URL.revokeObjectURL(url),30000);
    }
    async function exportChart(name,format){
        chartName.base=name;
        const chart=chartClone();
        if(!chart) return;
        if(format==="svg"){
            chartFile(chart.text,chartName("svg"),"svg");
            return;
        }
        const url=URL.createObjectURL(new Blob([chart.text],{type:"image/svg+xml;charset=utf-8"}));
        try{
            const img=new Image();
            await new Promise((ok,fail)=>{ img.onload=ok; img.onerror=fail; img.src=url; });
            const scale=Math.min(3,6000/chart.width,6000/chart.height);
            const canvas=document.createElement("canvas");
            canvas.width=Math.max(1,Math.round(chart.width*scale));
            canvas.height=Math.max(1,Math.round(chart.height*scale));
            const ctx=canvas.getContext("2d");
            ctx.fillStyle=getComputedStyle(document.body).backgroundColor||"#ffffff";
            ctx.fillRect(0,0,canvas.width,canvas.height);
            ctx.drawImage(img,0,0,canvas.width,canvas.height);
            const blob=await new Promise(ok=>canvas.toBlob(ok,"image/png"));
            if(blob) chartFile(blob,chartName("png"),"png");
        }catch{}
        finally{ URL.revokeObjectURL(url); }
    }
    function printChart(mono){
        if(!document.querySelector(".family-view .chart-svg")) return;
        document.body.classList.add("printing-chart");
        document.body.classList.toggle("printing-mono",!!mono);
        const done=()=>{ document.body.classList.remove("printing-chart","printing-mono"); window.removeEventListener("afterprint",done); };
        window.addEventListener("afterprint",done);
        window.print();
        setTimeout(done,1500);
    }
    document.addEventListener("keydown",e=>{
        const target=e.target;
        if(target && (target.tagName==="INPUT" || target.tagName==="TEXTAREA" || target.tagName==="SELECT" || target.isContentEditable)) return;
        if(e.ctrlKey || e.metaKey || e.altKey) return;
        if(e.key==="Escape"){
            if(document.body.classList.contains("presenting")){ document.querySelector(".view-present")?.click(); return; }
            const dismiss=document.querySelector(".dismiss");
            if(dismiss){ dismiss.click(); return; }
            const clear=document.querySelector(".clear-line");
            if(clear){ clear.click(); }
            return;
        }
        if(["1","2","3","4","5"].includes(e.key)){
            const button=document.querySelectorAll(".view-tabs button")[Number(e.key)-1];
            if(button && !button.disabled){ button.click(); e.preventDefault(); }
            return;
        }
        if(e.key==="f" || e.key==="F" || e.key==="а" || e.key==="А"){
            const fit=document.querySelector(".chart-fit");
            if(fit){ fit.click(); e.preventDefault(); return; }
            const full=document.querySelector(".zoom button[title='Показать всё']");
            if(full){ full.click(); e.preventDefault(); }
            return;
        }
        if(e.key==="+" || e.key==="="){
            const zoom=document.querySelector(".zoom button[title='Увеличить']");
            if(zoom){ zoom.click(); e.preventDefault(); }
            return;
        }
        if(e.key==="-"){
            const zoom=document.querySelector(".zoom button[title='Уменьшить']");
            if(zoom){ zoom.click(); e.preventDefault(); }
            return;
        }
        if(e.key==="ArrowRight" || e.key==="ArrowLeft"){
            if(host){ host.invokeMethodAsync("Adjacent",e.key==="ArrowRight"?1:-1); e.preventDefault(); }
        }
    });
    return {load,save,download,init,zoom,fit,theme,centerCharts,revealSelected,presentation,exportChart,printChart,reset:()=>zoom(1/scale),
        center:(a,b)=>requestAnimationFrame(()=>{scale=Math.max(scale,.88);center(a,b);}),wide:()=>innerWidth>850};
})();
