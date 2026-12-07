
document.addEventListener("DOMContentLoaded", function () {
    "use strict";

    const page = document.getElementById("rawChapterPage");

    if (!page) return;

    const chapterId = page.dataset.chapterId;

    const token = page.querySelector(
        'input[name="__RequestVerificationToken"]'
    ).value;

    const avatarFallback = page.dataset.avatarFallback;

    function notify(type, title, message) {
        if (typeof window.showToast === "function") {
            window.showToast(type, title, message, 4000);
        } else {
            console.log(title, message);
        }
    }

    async function post(url, data) {
        const body = new URLSearchParams({
            ...data,
            __RequestVerificationToken: token
        });

        const response = await fetch(url, {
            method: "POST",
            credentials: "same-origin",
            headers: {
                "Content-Type":
                    "application/x-www-form-urlencoded"
            },
            body
        });

        const result = await response.json().catch(() => null);

        if (!response.ok || !result || !result.success) {
            throw new Error(
                result?.message ||
                "Unable to complete the request."
            );
        }

        return result;
    }

    // ==============================
    // Image fallback
    // ==============================

    function bindImageFallback(image, fallback) {
        function handleError() {
            image.removeEventListener("error", handleError);
            image.src = fallback;
        }

        image.addEventListener("error", handleError);

        if (image.complete && image.naturalWidth === 0) {
            handleError();
        }
    }

    page.querySelectorAll(".raw-reader-avatar")
        .forEach(image => {
            bindImageFallback(image, avatarFallback);
        });

    page.querySelectorAll("[data-cover-fallback]")
        .forEach(image => {
            bindImageFallback(
                image,
                image.dataset.coverFallback
            );
        });

    // ==============================
    // Reading settings
    // ==============================

    const settingsKey = "raw-reading-settings";

    const fontSlider = document.getElementById("rawFontSize");

    const fontLabel = document.getElementById(
        "rawFontSizeValue"
    );

    const themeButtons = page.querySelectorAll(
        "[data-reading-theme]"
    );

    let settings = {
        theme: "light",
        fontSize: 18
    };

    try {
        const saved = JSON.parse(
            localStorage.getItem(settingsKey) || "{}"
        );

        if (["light", "dark", "sepia"].includes(saved.theme)) {
            settings.theme = saved.theme;
        }

        const size = Number(saved.fontSize);

        if (Number.isFinite(size) && size >= 14 && size <= 28) {
            settings.fontSize = size;
        }
    } catch {
        // Use default settings.
    }

    function applySettings() {
        page.dataset.theme = settings.theme;

        page.style.setProperty(
            "--reader-font-size",
            `${settings.fontSize}px`
        );

        fontSlider.value = settings.fontSize;

        fontLabel.textContent = `${settings.fontSize}px`;

        themeButtons.forEach(button => {
            const active =
                button.dataset.readingTheme === settings.theme;

            button.classList.toggle("is-active", active);

            button.setAttribute("aria-pressed", String(active));
        });

        try {
            localStorage.setItem(
                settingsKey,
                JSON.stringify(settings)
            );
        } catch {
            // Settings remain active for the current page.
        }
    }

    themeButtons.forEach(button => {
        button.addEventListener("click", function () {
            settings.theme = this.dataset.readingTheme;
            applySettings();
        });
    });

    fontSlider.addEventListener("input", function () {
        settings.fontSize = Number(this.value);
        applySettings();
    });

    document.getElementById("rawResetSettings")
        .addEventListener("click", function () {
            settings = {
                theme: "light",
                fontSize: 18
            };

            applySettings();
        });

    applySettings();

    // ==============================
    // Like / Unlike
    // ==============================

    const likeButton = document.getElementById("rawLikeButton");

    likeButton.addEventListener("click", async function () {
        if (likeButton.disabled) return;

        likeButton.disabled = true;

        try {
            const result = await post(page.dataset.likeUrl, {
                chapterId
            });

            const liked = result.isLiked === true;

            likeButton.classList.toggle("is-liked", liked);

            likeButton.setAttribute(
                "aria-pressed",
                String(liked)
            );

            document.getElementById("rawLikeIcon").className =
                `${liked ? "fa-solid" : "fa-regular"} fa-heart`;

            document.getElementById("rawLikeLabel")
                .textContent = liked ? "Liked" : "Like chapter";

            document.getElementById("rawLikeCount")
                .textContent = result.likeCount;

            document.getElementById("rawHeaderLikeCount")
                .textContent = result.likeCount;


        } catch (error) {
            notify("error", "Something went wrong", error.message);
        } finally {
            likeButton.disabled = false;
        }
    });

    // ==============================
    // Comments
    // ==============================

    const commentForm = document.getElementById("rawCommentForm");

    const commentInput = document.getElementById(
        "rawCommentContent"
    );

    const commentLength = document.getElementById(
        "rawCommentLength"
    );

    const commentList = document.getElementById("rawCommentList");

    const postButton = document.getElementById("rawPostComment");

    function updateCommentCount(count) {
        document.getElementById("rawCommentCount")
            .textContent = count;

        document.getElementById("rawHeaderCommentCount")
            .textContent = count;
    }

    function updateCommentLength() {
        commentLength.textContent =
            `${commentInput.value.length} / 1000`;
    }

    commentInput.addEventListener(
        "input",
        updateCommentLength
    );

    function createCommentElement(comment) {
        const item = document.createElement("div");

        item.className = "raw-comment-item";
        item.dataset.commentId = comment.commentId;

        const avatar = document.createElement("img");

        avatar.className = "raw-reader-avatar";
        avatar.alt = comment.username;
        avatar.src = comment.profilePicture || avatarFallback;

        bindImageFallback(avatar, avatarFallback);

        const body = document.createElement("div");
        body.className = "raw-comment-body";

        const heading = document.createElement("div");
        heading.className = "raw-comment-heading";

        const username = document.createElement("a");

        username.href = "/Profile/Index?userId=" +
            encodeURIComponent(comment.userId);

        username.textContent = comment.username;

        const date = document.createElement("time");

        date.textContent = new Date(
            comment.createAt
        ).toLocaleDateString("en-US", {
            month: "short",
            day: "2-digit",
            year: "numeric"
        });

        const deleteButton = document.createElement("button");

        deleteButton.type = "button";
        deleteButton.className = "raw-delete-comment";
        deleteButton.dataset.deleteComment = comment.commentId;

        deleteButton.setAttribute(
            "aria-label",
            "Delete comment"
        );

        const icon = document.createElement("i");
        icon.className = "fa-regular fa-trash-can";

        deleteButton.appendChild(icon);

        const content = document.createElement("p");

        // Use textContent to prevent HTML injection.
        content.textContent = comment.commentContent;

        heading.append(username, date, deleteButton);
        body.append(heading, content);
        item.append(avatar, body);

        return item;
    }

    commentForm.addEventListener("submit", async function (event) {
        event.preventDefault();

        const content = commentInput.value.trim();

        if (!content) {
            notify(
                "warning",
                "Empty comment",
                "Please enter your comment."
            );

            return;
        }

        if (content.length > 1000 || postButton.disabled) {
            return;
        }

        postButton.disabled = true;

        try {
            const result = await post(page.dataset.commentUrl, {
                chapterId,
                content
            });

            document.getElementById("rawEmptyComments")?.remove();

            commentList.prepend(
                createCommentElement(result.comment)
            );

            updateCommentCount(result.commentCount);

            commentInput.value = "";
            updateCommentLength();


        } catch (error) {
            notify("error", "Something went wrong", error.message);
        } finally {
            postButton.disabled = false;
        }
    });

    // ==============================
    // Delete comment
    // ==============================

    function showEmptyComments() {
        const empty = document.createElement("div");

        empty.id = "rawEmptyComments";
        empty.className = "raw-empty-state";

        const icon = document.createElement("i");
        icon.className = "fa-regular fa-comments";

        const title = document.createElement("p");
        title.textContent = "No comments yet.";

        const description = document.createElement("span");
        description.textContent =
            "Be the first to share your thoughts.";

        empty.append(icon, title, description);

        commentList.appendChild(empty);
    }

    const deleteDialog = document.createElement("dialog");
    deleteDialog.className = "raw-delete-dialog";
    deleteDialog.setAttribute("aria-labelledby", "rawDeleteTitle");
    deleteDialog.setAttribute("aria-describedby", "rawDeleteDescription");
    deleteDialog.innerHTML = `<form method="dialog"><div class="raw-delete-icon" aria-hidden="true"><i class="fa-solid fa-trash"></i></div><h2 id="rawDeleteTitle">Delete comment?</h2><p id="rawDeleteDescription">Are you sure you want to delete this comment? This action cannot be undone.</p><div class="raw-delete-actions"><button value="cancel" autofocus>Cancel</button><button value="delete">Delete comment</button></div></form>`;
    document.body.appendChild(deleteDialog);
    function confirmDelete() {
        if (deleteDialog.open) return Promise.resolve(false);
        deleteDialog.returnValue = "cancel";
        return new Promise(resolve => {
            deleteDialog.addEventListener("close", () => resolve(deleteDialog.returnValue === "delete"), { once: true });
            deleteDialog.showModal();
        });
    }
    commentList.addEventListener("click", async function (event) {
        const button = event.target.closest(
            "[data-delete-comment]"
        );

        if (!button || button.disabled) return;

        if (!await confirmDelete()) return;
        if (button.disabled || !button.isConnected) return;

        button.disabled = true;

        try {
            const result = await post(page.dataset.deleteUrl, {
                idComment: button.dataset.deleteComment,
                chapterId
            });

            button.closest(".raw-comment-item")?.remove();

            updateCommentCount(result.commentCount);

            if (!commentList.querySelector(".raw-comment-item")) {
                showEmptyComments();
            }

            notify(
                "success",
                "Comment deleted",
                result.message
            );

        } catch (error) {
            notify("error", "Something went wrong", error.message);
        } finally {
            button.disabled = false;
        }
    });
});
