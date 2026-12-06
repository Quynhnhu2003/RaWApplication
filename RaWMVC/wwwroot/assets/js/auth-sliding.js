(() => {
function init(){document.querySelectorAll('input[type=password]').forEach(input=>{
 if(input.dataset.rawEye) return; input.dataset.rawEye='1';
 let wrap=input.parentElement; if(!wrap.classList.contains('raw-auth-password')){wrap=document.createElement('div');wrap.className='raw-auth-password';input.before(wrap);wrap.append(input);}
 let button=wrap.querySelector('.raw-auth-eye');if(!button){button=document.createElement('button');button.type='button';button.className='raw-auth-eye';button.innerHTML='<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7"><path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7-10-7-10-7Z"/><circle cx="12" cy="12" r="3"/><path class="eye-slash" d="M3 3l18 18"/></svg>';wrap.append(button);}
 function set(show){input.type=show?'text':'password';button.setAttribute('aria-pressed',String(show));button.setAttribute('aria-label',show?'Hide password':'Show password');}
 button.hidden=false;set(false);button.addEventListener('click',()=>set(input.type==='password'));window.addEventListener('pagehide',()=>set(false));
 });} if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',init);else init();
})();