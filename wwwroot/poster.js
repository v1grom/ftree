window.poster = (() => {
    const dialog = document.querySelector("#poster");
    const preview = dialog.querySelector("img");
    const status = dialog.querySelector("output");
    const png = dialog.querySelector("[data-png]");
    const photos = dialog.querySelector("[name=photos]");
    const privacy = dialog.querySelector("[name=privacy]");
    let name, url, width, height;

    function node(parent, tag, attributes, value) {
        const element = document.createElementNS("http://www.w3.org/2000/svg", tag);
        for (const [key, val] of Object.entries(attributes)) element.setAttribute(key, val);
        if (value !== undefined) element.textContent = value;
        parent?.append(element);
        return element;
    }

    function render() {
        const cards = [...document.querySelectorAll("#world .person")];
        const xs = cards.map(c => c.offsetLeft), ys = cards.map(c => c.offsetTop);
        const x = Math.min(...xs) - 30, y = Math.min(...ys) - 84;
        const w = Math.max(...xs) + 222 - x, h = Math.max(...ys) + 118 - y;
        const svg = node(null, "svg", {width:w, height:h, viewBox:[x,y,w,h].join(" "),
            "font-family":"Arial, sans-serif", fill:"#203831"});
        node(svg,"rect",{x,y,width:w,height:h,fill:"#f6f7f3"});
        const ctx = document.createElement("canvas").getContext("2d");
        function label(parent,text,x,y,size,limit,bold=false) {
            const weight = bold ? 700 : 400;
            ctx.font = weight+" "+size+"px Arial";
            const length = ctx.measureText(text).width;
            const attrs = {x,y,"font-size":size,"font-weight":weight};
            if (length>limit) Object.assign(attrs,{textLength:limit,lengthAdjust:"spacingAndGlyphs"});
            node(parent,"text",attrs,text);
        }
        label(svg,privacy.checked ? "Семейное древо" : name,x+30,y+49,24,w-60,true);
        for (const link of document.querySelectorAll("#world svg path, #world svg rect")) {
            if (link.localName==="path") node(svg,"path",{d:link.getAttribute("d"),fill:"none",
                stroke:link.classList.contains("trace")?"#007d68":"#8ca49b","stroke-width":2});
            else node(svg,"rect",{x:link.getAttribute("x"),y:link.getAttribute("y"),width:8,height:8,fill:"#627f75"});
        }
        for (const card of cards) {
            const g = node(svg,"g",{transform:"translate("+card.offsetLeft+" "+card.offsetTop+")"});
            node(g,"rect",{width:192,height:88,rx:6,fill:"white",
                stroke:card.classList.contains("onpath")?"#007d68":"#b9cbc4","stroke-width":2});
            if (privacy.checked && card.dataset.private==="yes") {
                label(g,"Данные скрыты",33,49,15,140);
                continue;
            }
            const photo = photos.checked && card.querySelector("img")?.src;
            const left = photo ? 62 : 12;
            const limit = 180-left;
            if (photo) node(g,"image",{href:photo,x:10,y:21,width:44,height:46,preserveAspectRatio:"xMidYMid slice"});
            const full = card.querySelector("b").textContent;
            const maiden = card.querySelector(".maiden")?.textContent;
            const words = full.split(" ");
            const split = Math.max(1,Math.floor(words.length/2));
            const lines = full.length>limit/8 && words.length>1 ?
                [words.slice(0,split).join(" "),words.slice(split).join(" ")] : [full];
            let top = 28 - (lines.length-1)*8 + (maiden ? 0 : 7);
            for (const line of lines) {
                label(g,line,left,top,15,limit,true);
                top+=17;
            }
            if (maiden) {
                label(g,maiden,left,top,12,limit);
                top+=16;
            }
            label(g,card.querySelector("small").textContent,left,top+3,13,limit);
        }
        URL.revokeObjectURL(url);
        url = URL.createObjectURL(new Blob([new XMLSerializer().serializeToString(svg)],{type:"image/svg+xml"}));
        preview.src = url;
        const scale = Math.min(3, 12000/w, 12000/h, Math.sqrt(32000000/(w*h)));
        width = Math.max(1,Math.floor(w*scale));
        height = Math.max(1,Math.floor(h*scale));
        status.textContent = "Карточек — "+cards.length+" · PNG "+width+" × "+height;
        png.disabled = scale < 0.5;
        if (png.disabled) status.textContent += " · Для такого размера выберите SVG";
    }

    function save(href,extension) {
        const a=document.createElement("a");
        a.href=href;
        a.download=(privacy.checked?"Kindred":name)+"."+extension;
        a.click();
    }
    photos.onchange = privacy.onchange = render;
    dialog.querySelector("[data-svg]").onclick = () => save(url,"svg");
    dialog.querySelector("[data-print]").onclick = async () => {
        await preview.decode();
        window.print();
    };
    png.onclick = async () => {
        const source=url;
        png.disabled=true;
        try {
            await preview.decode();
            const canvas=document.createElement("canvas");
            canvas.width=width;
            canvas.height=height;
            canvas.getContext("2d").drawImage(preview,0,0,width,height);
            const blob=await new Promise(resolve=>canvas.toBlob(resolve));
            if(source!==url || !dialog.open) return;
            const href=URL.createObjectURL(blob);
            save(href,"png");
            setTimeout(()=>URL.revokeObjectURL(href),30000);
        } catch {
            status.textContent="Не удалось создать PNG. Попробуйте SVG.";
        } finally { if(source===url) png.disabled=false; }
    };
    dialog.onclose=()=>{preview.removeAttribute("src");URL.revokeObjectURL(url);};
    return title => {
        name=title;
        render();
        dialog.showModal();
    };
})();
