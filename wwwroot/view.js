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
    function init(ref){
        host=ref;
        if(!canvas){
            canvas=document.querySelector("#canvas");
            world=document.querySelector("#world");
            canvas.addEventListener("wheel",e=>{
                e.preventDefault();
                const box=canvas.getBoundingClientRect();
                zoom(Math.exp(-e.deltaY*.0015),e.clientX-box.left,e.clientY-box.top);
            },{passive:false});
            canvas.onpointerdown=e=>{
                if(e.button!==0||drag||e.target.closest(".zoom,.empty,.quick"))return;
                const card=e.target.closest(".person");
                (card||canvas).setPointerCapture(e.pointerId);
                if(card && world.classList.contains("compact-line"))return;
                drag={id:e.pointerId,card,sx:e.clientX,sy:e.clientY,x,y};
            };
            canvas.onpointermove=e=>{
                if(drag?.id!==e.pointerId)return;
                const dx=e.clientX-drag.sx,dy=e.clientY-drag.sy;
                if(!drag.moved && Math.hypot(dx,dy)<4)return;
                drag.moved=true;
                if(drag.card){
                    drag.dx=Math.round(dx/scale);
                    drag.dy=Math.round(dy/scale);
                    drag.card.style.transform='translate('+drag.dx+'px,'+drag.dy+'px)';
                }else{x=drag.x+dx;y=drag.y+dy;draw();}
            };
            canvas.onpointerup=canvas.onpointercancel=e=>{
                if(drag?.id!==e.pointerId)return;
                const d=drag;
                drag=null;
                if(d.card&&d.moved){
                    d.card.style.transform="";
                    if(e.type==="pointerup")host.invokeMethodAsync("Move",Number(d.card.dataset.id),
                        d.card.offsetLeft+96+d.dx,d.card.offsetTop+44+d.dy);
                }
            };
            window.addEventListener("resize",fit);
        }
        fit();
    }
    function theme(){
        const dark=root.dataset.theme==="dark" || (root.dataset.theme!=="light"&&matchMedia("(prefers-color-scheme: dark)").matches);
        root.dataset.theme=dark?"light":"dark";
        try{localStorage.theme=root.dataset.theme}catch{}
    }
    return {load,save,download,init,zoom,fit,theme,reset:()=>zoom(1/scale),
        center:(a,b)=>requestAnimationFrame(()=>center(a,b)),wide:()=>innerWidth>850};
})();
