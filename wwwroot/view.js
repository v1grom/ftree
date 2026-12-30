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
    function draw(){
        world.style.transform='translate('+x+'px,'+y+'px) scale('+scale+')';
        document.querySelector("#scale").textContent=Math.round(scale*100)+"%";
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
        scale=Math.max(scale,small.matches ? .86 : .78);
        center(focus.offsetLeft+96,focus.offsetTop+44);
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
    function init(ref,id){
        host=ref;
        if(!canvas){
            canvas=document.querySelector("#canvas");
            world=document.querySelector("#world");
            new MutationObserver(fitNames).observe(world,{childList:true,subtree:true,characterData:true});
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
            small.addEventListener("change",()=>host.invokeMethodAsync("ScreenChanged",small.matches));
            window.addEventListener("resize",()=>{if(!small.matches)fit();});
        }
        fitNames(); fit(); readable(id);
    }
    function theme(){
        const dark=root.dataset.theme==="dark" || (root.dataset.theme!=="light"&&matchMedia("(prefers-color-scheme: dark)").matches);
        root.dataset.theme=dark?"light":"dark";
        try{localStorage.theme=root.dataset.theme}catch{}
    }
    return {load,save,download,init,zoom,fit,theme,reset:()=>zoom(1/scale),
        center:(a,b)=>requestAnimationFrame(()=>{scale=Math.max(scale,.88);center(a,b);}),wide:()=>innerWidth>850};
})();
