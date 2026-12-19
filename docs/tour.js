"use strict";
(function () {
  const $ = sel => document.querySelector(sel);
  const root = document.documentElement;
  const images = window.lumaImages || {};
  const image = name => images[name] || "assets/" + name + ".png";
  const entries = [
    ["İki mod","Üç adımda başla","Tam otomatik modda önce aygıtı, sonra işlemi seç. Son adımda ayarları gözden geçir. Detaylı moddan tüm araçlara ulaşabilirsin.","USB bağlantısını ve disk türünü ayrı gör. Tür bildirilmezse isteğe bağlı olarak kendin belirtebilirsin.","auto-devices","auto-dark","M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z"],
    ["Disk sağlığı","Okuma hatalarını gör","256 bölgeli yüzey haritası, yavaş blokları ve okunamayan sektörleri ayrı renklerle gösterir. Sonucu başka bir diske TXT olarak kaydet.","Hızlı örnekleme en çok 256 MiB okur. Tam tarama tüm mantıksal sektörleri okumayı dener.","surface-result","surface-night","M2 12h6l3-7 3 14 3-7h5M12 2a10 10 0 1 0 0 20 10 10 0 1 0 0-20"],
    ["ISO atölyesi","Windows’u özelleştir","Bir ISO seç, sürümü belirle ve istersen Türkçe Q klavye, bölge ayarları ve ek dosyalar ekle. Yeni bir ISO kaydederken kaynak korunur.","USB’ye kurulum medyası yazmak tüm diski siler. Yerel kurulum tercihleri Windows sürümüne bağlıdır.","studio","studio","M5 8h14v9q0 5-5 5h-4q-5 0-5-5zM8 8V2h8v6M12 18v-6m-3 3 3-3 3 3"],
    ["Biçimlendir","Dosya sistemini seç","exFAT, NTFS veya FAT32 ile hızlı ya da tam biçimlendirme yap. İstersen diski tek bir GPT veya MBR bölümüyle hazırla.","Biçimlendirme seçilen bölümdeki verileri siler. Tek bölüme dönüştürme tüm diski siler.","format","full","M3 14 6 4h12l3 10M5 13h14q2 0 2 2v3q0 2-2 2H5q-2 0-2-2v-3q0-2 2-2M15 16.5h2"],
    ["Şifreleme","Verilerini koru","Uyumlu Windows sürümlerinde BitLocker kullan. Windows Home’da kendi sihirbazıyla çalışan VeraCrypt’i ayrıca kurabilirsin.","İçerik kasası şifreli yedek oluşturur. Kaynak USB’deki dosyalar açık kalır.","lock2","lock2","M7 10V7a5 5 0 1 1 10 0v3M6 10h12q2 0 2 2v7q0 2-2 2H6q-2 0-2-2v-7q0-2 2-2M12 14v3"],
    ["Yedekleme","Yedeğini doğrula","USB’den dosyaları kopyala veya tüm diskin imajını oluştur. Luma USB, kopyalanan içeriği SHA-256 ile denetler.","Yedeğini farklı bir fiziksel diske kaydet. İmaj, silinmiş dosya parçalarını da içerebilir.","backup","backup","M4 9h16v12H4zM3 4h18v5H3zM10 13h4"],
    ["Kurtarma","Kopyada dosya ara","Kurtarma imajı oluştur. Ardından JPEG, PNG, PDF ve ZIP dosyalarını imzalarından bulmayı dene.","Okunamayan aralıklar raporlanır. Dosya adları ve klasörler korunmaz, sonuçlar eksik olabilir.","recovery","recovery","M3 10a9 9 0 1 1 1 6M3 4v6h6M12 7v5l4 3"],
    ["Rozetler","İlerlemeyi izle","Doğrulanmış yedek al, bir dosyanın özetini hesapla veya USB’yi güvenle çıkar. Sekiz görevle beş seviyeyi keşfet.","Görevler isteğe bağlıdır. Biçimlendirme, onarım ve tekrar tarama puan kazandırmaz.","missions","missions","M6 3h12v7a6 6 0 0 1-12 0zM6 5H2v2q0 5 5 5M18 5h4v2q0 5-5 5M12 16v5M7 21h10"]
  ];
  const samples={
    0:[["Aygıtlar"],["İşlemler","actions","Bir işlem seçmek hiçbir dosyayı değiştirmez. Son adımda nasıl devam edeceğini görürsün."],["Hazırlık","plan-Format","Kullanım amacına göre exFAT, NTFS veya uygun boyuttaki aygıtlarda FAT32 önerilir."],["SSD","ssd","Harici SSD için sağlık ve yedekleme araçları öne çıkar."],["HDD","hdd","HDD’de önce yedekleme önerilir. Arıza uyarısında otomatik yazma seçenekleri kapanır."],["Detaylı","all-devices","USB’ler ve dahili diskler ayrı gruplardadır. Bilgisayarındaki diskleri salt okunur inceleyebilirsin."]],
    1:[["Yüzey taraması"],["Sistem diski","protected-health","Windows diskinin sağlık bilgilerini görüntüle. Yazma ve yüzey taraması kapalı kalır."],["SMART","sensors","Desteklenen aygıtlarda sıcaklık, aşınma ve çalışma saati okunabilir. Buradaki değerler örnektir."],["Sınırlı erişim","sensor-missing","Bazı USB denetleyicileri sensör verisini iletmez. Yönetici olarak tekrar ölç. Sonuç yoksa durum bilinmiyor."],["Bölüm planı","exclude","Yeni bölüm oluşturmak tüm diski siler. Aynı bölümü biçimlendirmek sınırları korur. Ham yazma ve yeniden bölümleme bu ayrımı kaldırabilir."]],
    2:[["ISO ayarları"],["Önyükleme","boot","Windows UEFI veya ham imaj modunu seç. Bu iki işlem de hedefteki tüm bölümleri siler."]],
    3:[["Ayırma birimi","units-help","? düğmesiyle dosya türünü seç. 5 KiB’lık örnekte boş kalan alanı karşılaştır. Öneriyi uygulamak yalnızca ayarı değiştirir."],["Hızlı","format","Hızlı biçimlendirme dosya sistemini yeniden oluşturur. Bazı veriler sonradan kurtarılabilir."],["Tam","full","Tam biçimlendirme seçilen birimin her sektörüne yazar. Görseldeki tek bölüme dönüştürme seçeneği tüm diski siler."]],
    4:[["İçerik kasası"],["BitLocker","lock0","BitLocker kullanılabilirliği Windows sürümüne bağlıdır. Örnek ekranda bu özellik kullanılamıyor."],["VeraCrypt","lock1","Ayrı kurulan VeraCrypt sihirbazında sistem dışı bölümü, aygıt numarasını ve boyutunu kontrol et."]],
    6:[["Kurtarma imajı"],["Doğrudan tara","recover","Kurtarılacak sürücüye yazma. Önce başka bir diskte kopya oluştur. Fiziksel arıza varsa uzman desteği al."],["Uyarı","caution","Sağlık uyarısında Tam otomatik mod, yazma işlemlerini gizleyerek kurtarmayı öne çıkarır."]]
  };
  const tabs = $(".tabs");
  const mode = matchMedia("(prefers-color-scheme: dark)");
  const reduced = matchMedia("(prefers-reduced-motion: reduce)");
  let current=0,example=0;
  const centerTab=animate=>{
    const selected=tabs.children[current];
    tabs.scrollTo({left:selected.offsetLeft-tabs.clientWidth/2+selected.clientWidth/2,behavior:animate&&!reduced.matches?"smooth":"instant"});
  };
  function showExample(i,animate) {
    example=i;
    const [label,,,tip,light,dark]=entries[current];
    const [caption,asset,hint]=samples[current]?.[i]||[];
    const screen=$("#screen");
    $("#featureTip").textContent=hint||tip;
    screen.src=image(asset||(root.classList.contains("dark")?dark:light));
    screen.alt="Luma USB · "+label+(caption?" · "+caption:"")+" ekranı";
    Array.from($("#examples").children).forEach((button,n)=>button.setAttribute("aria-pressed",n===i?"true":"false"));
    if(animate&&!reduced.matches) {
      screen.classList.remove("arrive");
      void screen.offsetHeight;
      screen.classList.add("arrive");
    }
  }
  function renderExamples(){
    const row=$("#examples"),options=samples[current]||[];
    row.hidden=!options.length;
    row.replaceChildren();
    options.forEach(([label],i)=>{
      const b=document.createElement("button");
      b.textContent=label;
      b.addEventListener("click",()=>showExample(i,true));
      row.appendChild(b);
    });
    showExample(0,false);
  }
  let themeOverride=null;
  function icon(path) {
    const svg=document.createElementNS("http://www.w3.org/2000/svg","svg");
    const line=document.createElementNS(svg.namespaceURI,"path");
    svg.setAttribute("viewBox","0 0 24 24");
    svg.setAttribute("aria-hidden","true");
    line.setAttribute("d",path);
    svg.appendChild(line);
    return svg;
  }
  function show(n, animate=true, keyboard=false) {
    current=(n+entries.length)%entries.length;
    const [,title,text,,,,path]=entries[current];
    const selected=tabs.children[current];
    Array.from(tabs.children).forEach((node,i)=>{
      node.setAttribute("aria-selected",i===current?"true":"false");
      node.tabIndex=i===current?0:-1;
    });
    if(keyboard)selected.focus({preventScroll:true});
    centerTab(animate);
    $("#panel").setAttribute("aria-labelledby",selected.id);
    $("#counter").textContent=String(current+1).padStart(2,"0")+" / "+String(entries.length).padStart(2,"0");
    $(".feature-icon").replaceChildren(icon(path));
    $("#featureTitle").textContent=title;
    $("#featureText").textContent=text;
    renderExamples();
    if(animate && !reduced.matches) {
      $(".story").classList.remove("arrive");
      $("#screen").classList.remove("arrive");
      void $("#panel").offsetHeight;
      $(".story").classList.add("arrive");
      $("#screen").classList.add("arrive");
    }
  }
  entries.forEach(([label,,,,,,path],i)=>{
    const button=document.createElement("button");
    button.id="feature-"+i;
    button.setAttribute("role","tab");
    button.setAttribute("aria-controls","panel");
    button.append(icon(path),document.createTextNode(label));
    button.addEventListener("click",()=>show(i));
    tabs.appendChild(button);
  });
  tabs.addEventListener("keydown",ev=>{
    const keys={ArrowLeft:current-1,ArrowRight:current+1,Home:0,End:entries.length-1};
    if(Object.hasOwn(keys,ev.key)){ev.preventDefault();show(keys[ev.key],true,true);}
  });
  $(".prev").onclick=()=>show(current-1);
  $(".next").onclick=()=>show(current+1);
  function theme() {
    const d=themeOverride===null?mode.matches:themeOverride;
    root.classList.toggle("dark",d);
    $("#theme").setAttribute("aria-label",d?"Açık görünüme geç":"Koyu görünüme geç");
    $("#theme use").setAttribute("href",d?"#sun":"#moon");
    showExample(example,false);
  }
  $("#theme").onclick=()=>{themeOverride=!root.classList.contains("dark");theme();};
  show(0,false);
  mode.addEventListener("change",theme);
  theme();
  const skins=[["setup-intro","Açık görünüm · Buz"],["setup-dark","Koyu görünüm · Orkide"],["setup-install","Başlangıç modu · Nane"]];
  document.querySelectorAll("[data-skin]").forEach(button=>button.addEventListener("click",()=>{
    const [name,alt]=skins[Number(button.dataset.skin)];
    document.querySelectorAll("[data-skin]").forEach(node=>node.setAttribute("aria-pressed",node===button?"true":"false"));
    $("#skinNote").textContent=alt;
    $("#skinImage").alt=alt;
    $("#skinImage").src=image(name);
  }));
  const dialog=$("#viewer");
  $("#expand").onclick=()=>{
    $("#bigImage").src=$("#screen").src;
    $("#bigImage").alt=$("#screen").alt;
    dialog.showModal();
  };
  dialog.onclick=ev=>{if(ev.target===dialog)dialog.close();};
  const anchors=Array.from(document.querySelectorAll(".links a"));
  const onScroll=()=>{
    let active=null;
    for(const a of anchors)if($(a.hash).getBoundingClientRect().top<150)active=a;
    if(scrollY>0 && window.innerHeight+scrollY>=root.scrollHeight-3)active=anchors[anchors.length-1];
    for(const a of anchors){
      a.classList.toggle("active",a===active);
      if(a===active)a.setAttribute("aria-current","location");else a.removeAttribute("aria-current");
    }
  };
  addEventListener("resize",()=>{centerTab(false);onScroll();});
  addEventListener("scroll",onScroll,{passive:true});onScroll();
})();
