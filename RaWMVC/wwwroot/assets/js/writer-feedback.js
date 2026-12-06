window.writerNotice = function(message, ok=false) {
 const host=document.getElementById('rawToastContainer') || document.body;
 const n=document.createElement('div'); n.className='writer-feedback-toast '+(ok?'is-success':'is-error'); n.setAttribute('role',ok?'status':'alert'); n.textContent=message;
 const close=document.createElement('button'); close.type='button'; close.textContent='×'; close.setAttribute('aria-label','Dismiss'); close.onclick=()=>n.remove(); n.append(close); host.append(n); setTimeout(()=>n.remove(),4500);
};
