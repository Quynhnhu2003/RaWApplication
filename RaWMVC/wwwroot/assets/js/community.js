
(() => {
    "use strict";

    const page = document.getElementById(
        "rawCommunityPage"
    );

    if (!page) return;

    const MAX_POST_LENGTH = 1000;

    const createForm = page.querySelector(
        "#rcCreatePostForm"
    );

    const postContent = page.querySelector(
        "#rcPostContent"
    );

    const postCounter = page.querySelector(
        "#rcPostCounter"
    );

    const publishButton = page.querySelector(
        "#rcPublishButton"
    );

    const createError = page.querySelector(
        "#rcCreateError"
    );

    const dialog = page.querySelector(
        "#rcPostDialog"
    );

    const dialogForm = page.querySelector(
        "#rcDialogForm"
    );

    const dialogTitle = page.querySelector(
        "#rcDialogTitle"
    );

    const dialogDescription = page.querySelector(
        "#rcDialogDescription"
    );

    const dialogEditor = page.querySelector(
        "#rcDialogEditor"
    );

    const dialogContent = page.querySelector(
        "#rcDialogContent"
    );

    const dialogCounter = page.querySelector(
        "#rcDialogCounter"
    );

    const dialogSubmit = page.querySelector(
        "#rcDialogSubmit"
    );

    const dialogError = page.querySelector(
        "#rcDialogError"
    );

    let isCreating = false;

    let isDialogSubmitting = false;

    let dialogMode = null;

    let selectedPost = null;

    let announcementTimer = null;

    const FLASH_KEY = "raw.community.flash";

    // ========================================
    // 1. Anti-forgery token
    // ========================================

    function getToken() {
        return page.querySelector(
            '#rawCommunityToken input[name="__RequestVerificationToken"]'
        )?.value;
    }

    // ========================================
    // 2. Shared AJAX request
    // ========================================

    async function postRequest(url, values) {

        if (!url) {
            throw new Error(
                "The requested action is unavailable."
            );
        }

        const token = getToken();

        if (!token) {
            throw new Error(
                "Security token is missing. Please refresh the page."
            );
        }

        const body = new URLSearchParams();

        Object.entries(values).forEach(
            ([key, value]) => {
                body.set(key, String(value ?? ""));
            }
        );

        body.set(
            "__RequestVerificationToken",
            token
        );

        const response = await fetch(url, {
            method: "POST",

            credentials: "same-origin",

            headers: {
                "Content-Type":
                    "application/x-www-form-urlencoded;charset=UTF-8",

                "X-Requested-With":
                    "XMLHttpRequest",

                "Accept":
                    "application/json"
            },

            body
        });

        if (response.redirected ||
            response.status === 401) {

            throw new Error(
                "Your session may have expired. Please refresh and sign in again."
            );
        }

        const contentType =
            response.headers.get("content-type") || "";

        let result = null;

        if (contentType.includes("application/json")) {
            result = await response.json();
        }

        if (!response.ok ||
            result?.success !== true) {

            const fallbackMessages = {
                400: "Invalid request. Please refresh and try again.",

                403: "You do not have permission to perform this action.",

                404: "This content is no longer available.",

                409: "The content has changed. Please refresh the page.",

                500: "An unexpected server error occurred."
            };

            throw new Error(
                result?.message ||
                fallbackMessages[response.status] ||
                "Unable to complete the request."
            );
        }

        return result;
    }

    // ========================================
    // 3. Notification
    // ========================================

    function notify(type, title, message) {

        if (typeof window.showToast === "function") {

            try {
                window.showToast(
                    type,
                    title,
                    message,
                    4000
                );

                return;
            } catch (error) {
                console.warn(error);
            }
        }

        const announcement = page.querySelector(
            "#rcAnnouncement"
        );

        if (!announcement) return;

        announcement.textContent =
            `${title}: ${message}`;

        announcement.hidden = false;

        window.clearTimeout(announcementTimer);

        announcementTimer = window.setTimeout(
            () => {
                announcement.hidden = true;
            },
            4500
        );
    }

    function saveFlash(message) {

        try {
            sessionStorage.setItem(
                FLASH_KEY,
                message
            );
        } catch {
            // Storage may be unavailable.
        }
    }

    function restoreFlash() {

        try {
            const message =
                sessionStorage.getItem(FLASH_KEY);

            if (!message) return;

            sessionStorage.removeItem(FLASH_KEY);

            notify(
                "success",
                "Community",
                message
            );
        } catch {
            // Storage may be unavailable.
        }
    }

    // ========================================
    // 4. Form helpers
    // ========================================

    function setError(element, message = "") {

        if (!element) return;

        element.textContent = message;

        element.hidden = !message;
    }

    function updateCounter(input, counter) {

        if (!input || !counter) return;

        const length = input.value.length;

        counter.textContent =
            `${length} / ${MAX_POST_LENGTH}`;

        counter.classList.toggle(
            "is-limit",
            length >= MAX_POST_LENGTH
        );
    }

    function validateContent(value) {

        const content = value.trim();

        if (!content) {
            throw new Error(
                "Please enter your post content."
            );
        }

        if (content.length > MAX_POST_LENGTH) {
            throw new Error(
                "Post content cannot exceed 1000 characters."
            );
        }

        return content;
    }

    function setButtonBusy(
        button,
        busy,
        busyText
    ) {

        if (!button) return;

        if (busy) {

            button.dataset.originalLabel =
                button.innerHTML;

            button.disabled = true;

            button.textContent = busyText;

            button.setAttribute(
                "aria-busy",
                "true"
            );

        } else {

            button.disabled = false;

            button.removeAttribute("aria-busy");

            if (button.dataset.originalLabel) {

                // Restore only original static button markup.
                button.innerHTML =
                    button.dataset.originalLabel;

                delete button.dataset.originalLabel;
            }
        }
    }

    // ========================================
    // 5. Avatar fallback
    // ========================================

    function applyAvatarFallback() {

        const fallback =
            page.dataset.avatarFallback;

        if (!fallback) return;

        page.querySelectorAll(
            "[data-community-avatar]"
        ).forEach(image => {

            function handleError() {

                if (image.dataset.fallbackApplied) {
                    return;
                }

                image.dataset.fallbackApplied = "true";

                image.src = fallback;
            }

            image.addEventListener(
                "error",
                handleError
            );

            if (image.complete &&
                image.naturalWidth === 0) {

                handleError();
            }
        });
    }

    // ========================================
    // 6. Relative time
    // ========================================

    function formatRelativeTime(value) {

        const date = new Date(value);

        if (Number.isNaN(date.getTime())) {
            return null;
        }

        const seconds = Math.floor(
            (Date.now() - date.getTime()) / 1000
        );

        if (seconds < 0) {
            return date.toLocaleDateString("en-US", {
                month: "short",
                day: "numeric",
                year: "numeric"
            });
        }

        if (seconds < 60) {
            return "Just now";
        }

        const minutes = Math.floor(seconds / 60);

        if (minutes < 60) {
            return `${minutes} minute${minutes === 1 ? "" : "s"} ago`;
        }

        const hours = Math.floor(minutes / 60);

        if (hours < 24) {
            return `${hours} hour${hours === 1 ? "" : "s"} ago`;
        }

        const days = Math.floor(hours / 24);

        if (days === 1) {
            return "Yesterday";
        }

        if (days < 7) {
            return `${days} days ago`;
        }

        return date.toLocaleDateString("en-US", {
            month: "short",
            day: "numeric",
            year: "numeric"
        });
    }

    function updateRelativeTimes() {

        page.querySelectorAll(
            "[data-community-time]"
        ).forEach(element => {

            const value =
                element.getAttribute("datetime");

            const formatted =
                formatRelativeTime(value);

            if (!formatted) return;

            element.title = new Date(
                value
            ).toLocaleString("en-US");

            element.textContent = formatted;
        });
    }

    // ========================================
    // 7. Create post
    // ========================================

    postContent?.addEventListener(
        "input",
        () => {

            updateCounter(
                postContent,
                postCounter
            );

            setError(createError);
        }
    );

    createForm?.addEventListener(
        "submit",
        async event => {

            event.preventDefault();

            if (isCreating) return;

            setError(createError);

            try {

                const content =
                    validateContent(
                        postContent.value
                    );

                isCreating = true;

                setButtonBusy(
                    publishButton,
                    true,
                    "Publishing..."
                );

                const result = await postRequest(
                    page.dataset.createUrl,
                    { content }
                );

                postContent.value = "";

                updateCounter(
                    postContent,
                    postCounter
                );

                saveFlash(
                    result.message ||
                    "Your post has been published."
                );

                // Return to the latest feed so that
                // the new post is immediately visible.
                const url = new URL(
                    page.dataset.indexUrl,
                    window.location.href
                );

                url.searchParams.set(
                    "filter",
                    "all"
                );

                url.searchParams.set(
                    "sort",
                    "latest"
                );

                url.searchParams.set(
                    "page",
                    "1"
                );

                window.location.assign(url.href);

            } catch (error) {

                setError(
                    createError,
                    error.message
                );

            } finally {

                isCreating = false;

                setButtonBusy(
                    publishButton,
                    false
                );
            }
        }
    );

    // ========================================
    // 8. Post options menu
    // ========================================

    function closeMenus(except = null) {

        page.querySelectorAll(
            ".rc-post-menu[open]"
        ).forEach(menu => {

            if (menu !== except) {
                menu.removeAttribute("open");
            }
        });
    }

    page.querySelectorAll(
        ".rc-post-menu"
    ).forEach(menu => {

        menu.addEventListener(
            "toggle",
            () => {
                if (menu.open) {
                    closeMenus(menu);
                }
            }
        );
    });

    document.addEventListener(
        "click",
        event => {

            if (!event.target.closest(".rc-post-menu")) {
                closeMenus();
            }
        }
    );

    // ========================================
    // 9. Edit / Delete dialog
    // ========================================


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

    let inlineActive = false;
    function openPostDialog(mode, card) {
        if (inlineActive) return;
        if (mode === "edit" && card) {
            closeMenus();
            inlineEdit(card, "[data-post-content]", 1000, content => postRequest(page.dataset.editUrl, {idPost:card.dataset.postId,content}), (message, failure) => notify(failure ? "error" : "success", failure ? "Error" : "Community", message), value => inlineActive = value);
            return;
        }

        if (!dialog || !card ||
            isDialogSubmitting) {
            return;
        }

        const id = card.dataset.postId;

        if (!id) return;

        dialogMode = mode;

        selectedPost = {
            id,
            card
        };

        setError(dialogError);

        closeMenus();

        if (mode === "edit") {

            dialogTitle.textContent =
                "Edit your post";

            dialogDescription.textContent =
                "Update your thoughts and keep the conversation going.";

            dialogEditor.hidden = false;

            dialogContent.required = true;

            dialogContent.value =
                card.querySelector(
                    "[data-post-content]"
                )?.textContent || "";

            dialogSubmit.textContent =
                "Save changes";

            dialogSubmit.classList.remove(
                "rc-button-danger"
            );

            dialogSubmit.classList.add(
                "rc-button-primary"
            );

            updateCounter(
                dialogContent,
                dialogCounter
            );

        } else {

            dialogTitle.textContent =
                "Delete this discussion?";

            dialogDescription.textContent =
                "This post and all its replies will be permanently deleted. This action cannot be undone.";

            dialogEditor.hidden = true;

            dialogContent.required = false;

            dialogContent.value = "";

            dialogSubmit.textContent =
                "Delete post";

            dialogSubmit.classList.remove(
                "rc-button-primary"
            );

            dialogSubmit.classList.add(
                "rc-button-danger"
            );
        }

        if (!dialog.open) {
            dialog.showModal();
        }

        if (mode === "edit") {
            dialogContent.focus();
        }
    }

    function closeDialog() {

        if (isDialogSubmitting) return;

        if (dialog?.open) {
            dialog.close();
        }
    }

    dialog?.addEventListener(
        "close",
        () => {

            dialogMode = null;

            selectedPost = null;

            setError(dialogError);
        }
    );

    dialog?.addEventListener(
        "cancel",
        event => {

            if (isDialogSubmitting) {
                event.preventDefault();
            }
        }
    );

    dialogContent?.addEventListener(
        "input",
        () => {

            updateCounter(
                dialogContent,
                dialogCounter
            );

            setError(dialogError);
        }
    );

    // ========================================
    // 10. Submit dialog
    // ========================================

    dialogForm?.addEventListener(
        "submit",
        async event => {

            event.preventDefault();

            if (isDialogSubmitting ||
                !selectedPost ||
                !dialogMode) {
                return;
            }

            setError(dialogError);

            const mode = dialogMode;

            const post = selectedPost;

            try {

                let values = {
                    idPost: post.id
                };

                if (mode === "edit") {

                    values.content =
                        validateContent(
                            dialogContent.value
                        );
                }

                isDialogSubmitting = true;

                setButtonBusy(
                    dialogSubmit,
                    true,
                    mode === "edit"
                        ? "Saving..."
                        : "Deleting..."
                );

                const result = await postRequest(
                    mode === "edit"
                        ? page.dataset.editUrl
                        : page.dataset.deleteUrl,
                    values
                );

                saveFlash(
                    result.message ||
                    "Discussion updated."
                );

                // Reload current query so that
                // search results, pagination,
                // statistics and sidebar rankings
                // stay consistent with the database.
                window.location.reload();

            } catch (error) {

                setError(
                    dialogError,
                    error.message
                );

            } finally {

                isDialogSubmitting = false;

                setButtonBusy(
                    dialogSubmit,
                    false
                );
            }
        }
    );

    // ========================================
    // 11. Delegated interactions
    // ========================================

    page.addEventListener(
        "click",
        event => {

            const focusButton =
                event.target.closest(
                    "[data-focus-composer]"
                );

            if (focusButton) {

                const composer = page.querySelector(
                    "#rcComposer"
                );

                const reduceMotion =
                    window.matchMedia(
                        "(prefers-reduced-motion: reduce)"
                    ).matches;

                composer?.scrollIntoView({
                    behavior: reduceMotion
                        ? "auto"
                        : "smooth",

                    block: "center"
                });

                postContent?.focus({
                    preventScroll: true
                });

                return;
            }

            if (event.target.closest(
                "[data-close-dialog]"
            )) {

                closeDialog();

                return;
            }

            const editButton =
                event.target.closest(
                    "[data-edit-post]"
                );

            if (editButton) {

                openPostDialog(
                    "edit",
                    editButton.closest(
                        "[data-post-card]"
                    )
                );

                return;
            }

            const deleteButton =
                event.target.closest(
                    "[data-delete-post]"
                );

            if (deleteButton) {

                openPostDialog(
                    "delete",
                    deleteButton.closest(
                        "[data-post-card]"
                    )
                );
            }
        }
    );

    // ========================================
    // 12. Sorting
    // ========================================

    const sortSelect = page.querySelector(
        "#rcSort"
    );

    sortSelect?.addEventListener(
        "change",
        () => {
            sortSelect.form?.requestSubmit();
        }
    );

    // ========================================
    // 13. Initialization
    // ========================================

    applyAvatarFallback();

    updateRelativeTimes();

    updateCounter(
        postContent,
        postCounter
    );

    restoreFlash();

})();
