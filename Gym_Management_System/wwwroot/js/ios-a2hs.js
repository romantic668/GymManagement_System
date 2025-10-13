(function(){
  var isIOS = /iPad|iPhone|iPod/.test(navigator.userAgent) && !window.MSStream;
  var isStandalone = window.matchMedia('(display-mode: standalone)').matches || navigator.standalone;
  if (!isIOS || isStandalone) return;
  if (localStorage.getItem('a2hs-ios-dismiss')) return;
  var tip = document.createElement('div');
  tip.style.cssText='position:fixed;left:12px;right:12px;bottom:12px;padding:12px 14px;background:#111;color:#fff;border-radius:12px;line-height:1.4;font-size:14px;z-index:10000;box-shadow:0 8px 24px rgba(0,0,0,.25)';
  tip.innerHTML='Add this app to your Home Screen:<b>Tap Safari’s bottom toolbar “Share”</b> → <b>then “Add to Home Screen”</b>。 <a id="a2hs-close" style="color:#0d6efd;margin-left:8px;cursor:pointer;font-weight:700;">Got it</a>';
  setTimeout(function(){ document.body.appendChild(tip); }, 1200);
  document.addEventListener('click', function(e){ if(e.target && e.target.id==='a2hs-close'){ localStorage.setItem('a2hs-ios-dismiss','1'); tip.remove(); }});
})();