(() => {
 const root=document.getElementById('rawGuestHome');
 if(!root || !('IntersectionObserver' in window) || matchMedia('(prefers-reduced-motion: reduce)').matches) return;
 const format=new Intl.NumberFormat('en-US');
 function count(el){const target=Number(el.dataset.rgCount);if(!Number.isSafeInteger(target)||target<0)return;let start;el.textContent='0';function tick(now){start??=now;const p=Math.min(1,(now-start)/1800);el.textContent=format.format(Math.round(target*(1-(1-p)**3)));if(p<1)requestAnimationFrame(tick);}requestAnimationFrame(tick);}
 const observer=new IntersectionObserver(entries=>{for(const e of entries){if(!e.isIntersecting)continue;e.target.classList.add('rg-visible');e.target.querySelectorAll('[data-rg-count]').forEach(count);observer.unobserve(e.target);}},{threshold:.15});
 const elements=root.querySelectorAll('[data-rg-reveal]');
 elements.forEach(el=>{const index=Array.from(el.parentElement.children).indexOf(el);el.style.setProperty('--rg-delay',`${Math.min(index%5,4)*100}ms`);observer.observe(el);});
 root.classList.add('rg-motion');
})();
