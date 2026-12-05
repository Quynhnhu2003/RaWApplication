(() => {
  "use strict";
  document.querySelectorAll("[data-rd-root]").forEach(root => {
    const token = root.querySelector('input[name="__RequestVerificationToken"]')?.value;
    const dialog = root.querySelector("[data-rd-dialog]");
    const form = dialog.querySelector("[data-rd-dialog-form]");
    const edit = form.elements.content;
    const error = form.querySelector("[data-rd-error]");
    const submit = form.querySelector("[data-rd-submit]");
    let pending = null, busy = false;
    function notify(message, failure = false) {
      root.querySelector("[data-rd-status]").textContent = message;
      if (typeof window.showToast === "function") window.showToast(failure ? "error" : "success", failure ? "Error" : "Community", message, 4000);
    }
    async function send(url, fields) {
      if (!token || !url) throw new Error("Missing request configuration. Refresh the page.");
      const response = await fetch(url, {method:"POST", credentials:"same-origin", headers:{"Content-Type":"application/x-www-form-urlencoded", "Accept":"application/json"}, body:new URLSearchParams({...fields,__RequestVerificationToken:token})});
      if (response.redirected) throw new Error("Your session may have expired. Refresh and sign in again.");
      const data = await response.json().catch(() => null);
      if (!response.ok || !data?.success) throw new Error(data?.message || `Request failed (${response.status}). Refresh and try again.`);
      return data;
    }
    function reload() {
      if (!root.hasAttribute("data-rd-detail")) location.hash = "conversation";
      location.reload();
    }
    function count(input) {
      const counter = input.closest("form")?.querySelector("[data-rd-counter]");
      if (counter) counter.textContent = `${input.value.length} / ${input.maxLength}`;
    }
    root.querySelectorAll("[data-rd-avatar]").forEach(img => {
      const fallback = () => { if (!img.dataset.rdFallback) {img.dataset.rdFallback = "1";img.src = "/assets/img/default_avatar.jpg";} };
      img.addEventListener("error", fallback);
      if (img.complete && !img.naturalWidth) fallback();
    });
    root.addEventListener("input", e => { if (e.target.matches("textarea")) count(e.target); });
    root.addEventListener("submit", async e => {
      const composer = e.target.closest("[data-rd-form]");
      if (!composer) return;
      e.preventDefault(); if (busy) return;
      const input = composer.elements.content, content = input.value.trim();
      if (!content || content.length > input.maxLength) {notify("Please enter valid content.",true);return;}
      const button = composer.querySelector('button[type="submit"]');
      busy = true; button.disabled = true;
      try {
        const reply = composer.dataset.rdForm === "reply";
        const data = await send(reply ? root.dataset.replyUrl : root.dataset.createUrl, reply ? {postId:composer.dataset.postId,content} : {content});
        notify(data.message); reload();
      } catch(err) {notify(err.message,true);busy=false;button.disabled=false;}
    });
    root.addEventListener("click", e => {
      const button = e.target.closest("[data-rd-action]");
      if (!button || busy) return;
      const card = button.closest("[data-reply-card], [data-rd-post]");
      if (!card) return;
      const action = button.dataset.rdAction, reply = action.endsWith("reply"), deleting = action.startsWith("delete");
      pending = {action,reply,deleting,card};
      form.reset(); error.textContent = "";
      form.querySelector("h2").textContent = `${deleting ? "Delete" : "Edit"} ${reply ? "reply" : "post"}`;
      form.querySelector("[data-rd-edit-fields]").hidden = deleting;
      const confirm = form.querySelector("[data-rd-confirm]");
      confirm.hidden = !deleting; confirm.textContent = reply ? "Permanently delete this reply?" : "Permanently delete this post and all its replies?";
      edit.disabled = deleting; edit.required = !deleting; edit.maxLength = reply ? 300 : 1000;
      edit.value = deleting ? "" : card.querySelector("[data-rd-content]").textContent;
      count(edit); submit.textContent = deleting ? "Delete" : "Save changes"; dialog.showModal();
    });
    form.querySelector("[data-rd-cancel]").addEventListener("click", () => {if (!busy) dialog.close();});
    dialog.addEventListener("cancel", e => {if (busy) e.preventDefault();});
    form.addEventListener("submit", async e => {
      e.preventDefault(); if (busy || !pending) return;
      const {reply,deleting,card} = pending;
      const fields = {idPost:card.dataset.postId};
      if (reply) fields.idReply = card.dataset.replyId;
      if (!deleting) {fields.content=edit.value.trim();if (!fields.content || fields.content.length > edit.maxLength) {error.textContent="Please enter valid content.";return;}}
      const url = reply ? (deleting ? root.dataset.deleteReplyUrl : root.dataset.editReplyUrl) : (deleting ? root.dataset.deleteUrl : root.dataset.editUrl);
      busy=true;submit.disabled=true;error.textContent="";
      try {
        const data=await send(url,fields);dialog.close();notify(data.message);
        if (deleting && !reply && root.hasAttribute("data-rd-detail")) location.assign(root.dataset.feedUrl); else reload();
      } catch(err) {error.textContent=err.message;busy=false;submit.disabled=false;}
    });
  });
})();
