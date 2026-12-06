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
      const status = root.querySelector("[data-rd-status]"); if (status) status.textContent = message;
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

    function inlineEdit(card, selector, limit, save, feedback, lock) {
        const original = card.querySelector(selector);
        if (!original || card.querySelector('.raw-inline-editor')) return;
        const form = document.createElement('form');
        form.className = 'raw-inline-editor';
        const input = document.createElement('textarea');
        input.value = original.textContent;
        input.maxLength = limit; input.required = true; input.rows = 5;
        input.setAttribute('aria-label', 'Edit content');
        const counter = document.createElement('small');
        const error = document.createElement('div'); error.setAttribute('role','alert');
        const actions = document.createElement('div'); actions.className = 'raw-inline-actions';
        const cancel = document.createElement('button'); cancel.type = 'button'; cancel.textContent = 'Cancel';
        const submit = document.createElement('button'); submit.type = 'submit'; submit.textContent = 'Save changes';
        actions.append(cancel, submit); form.append(input, counter, error, actions);
        const buttons = [...card.querySelectorAll('button')].filter(b => !b.disabled);
        buttons.forEach(b => b.disabled = true);
        original.hidden = true; original.after(form);
        let saving = false;
        function update() { counter.textContent = `${input.value.length} / ${limit}`; submit.disabled = saving || !input.value.trim() || input.value.length > limit; }
        function close() { form.remove(); original.hidden = false; buttons.forEach(b => b.disabled = false); lock(false); }
        lock(true); update(); input.focus();
        input.addEventListener('input', update);
        cancel.addEventListener('click', () => { if (!saving) close(); });
        form.addEventListener('keydown', e => { if (e.key === 'Escape' && !saving) { e.preventDefault(); close(); } });
        form.addEventListener('submit', async e => {
            e.preventDefault(); if (saving || !input.value.trim() || input.value.length > limit) return;
            saving = true; input.disabled = cancel.disabled = true; update(); error.textContent = '';
            let result;
            try { result = await save(input.value.trim()); }
            catch (err) { error.textContent = err.message; saving = false; input.disabled = cancel.disabled = false; update(); feedback(err.message, true); return; }
            original.textContent = result.postContent ?? result.replyContent ?? input.value.trim();
            close(); feedback(result.message || 'Changes saved.', false);
        });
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
      if (!deleting) {
        inlineEdit(card, "[data-rd-content]", reply ? 300 : 1000, content => send(reply ? root.dataset.editReplyUrl : root.dataset.editUrl, {...(reply ? {idReply:card.dataset.replyId} : {}),idPost:card.dataset.postId,content}), notify, value => busy = value);
        return;
      }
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
