
(function () {
    "use strict";

    const page = document.getElementById("rawReadingListPage");

    if (!page) return;

    const $ = selector => page.querySelector(selector);
    const $$ = selector => Array.from(page.querySelectorAll(selector));

    const storyList = $("#rldStoryList");
    const search = $("#rldSearch");
    const sort = $("#rldSort");

    const dialog = $("#rldDialog");
    const dialogForm = $("#rldDialogForm");
    const dialogTitle = $("#rldDialogTitle");
    const dialogDescription = $("#rldDialogDescription");
    const dialogName = $("#rldDialogName");
    const dialogError = $("#rldDialogError");
    const dialogSubmit = $("#rldDialogSubmit");
    const nameField = $("#rldNameField");

    const readingListId = page.dataset.listId;

    const isDefault = page.dataset.isDefault === "true";

    let dialogState = null;
    let isSubmitting = false;
    let notificationTimer;

    // ========================================
    // 1. Notifications
    // ========================================

    function notify(type, title, message) {

        if (typeof window.showToast === "function") {

            window.showToast(type, title, message, 4000);

            return;
        }

        const announcement = $("#rldAnnouncement");
        if (!announcement) return;
        announcement.dataset.type = type;

        announcement.textContent = `${title}: ${message}`;

        clearTimeout(notificationTimer);

        notificationTimer = setTimeout(() => {

            announcement.textContent = "";

        }, 4000);
    }

    // ========================================
    // 2. Secure POST Request
    // ========================================

    function getToken() {

        return $(
            '#rawReadingListToken input[name="__RequestVerificationToken"]'
        )?.value;
    }

    async function post(url, data) {

        const token = getToken();

        if (!token) {

            throw new Error(
                "Security token is missing. Please refresh the page."
            );
        }

        const body = new URLSearchParams();

        Object.entries(data).forEach(([key, value]) => {

            if (value !== null && value !== undefined) {

                body.set(key, String(value));
            }
        });

        body.set("__RequestVerificationToken", token);

        const response = await fetch(url, {

            method: "POST",

            credentials: "same-origin",

            headers: {

                "Content-Type":
                    "application/x-www-form-urlencoded;charset=UTF-8",

                "X-Requested-With": "XMLHttpRequest",

                "Accept": "application/json"
            },

            body
        });

        if (response.redirected) {

            throw new Error(
                "Your session may have expired. Please refresh the page."
            );
        }

        const result = await response.json().catch(() => null);

        if (!response.ok || !result?.success) {

            throw new Error(

                result?.message ||

                (response.status === 400
                    ? "Invalid request. Please refresh and try again."
                    : "Unable to complete the request. Please try again.")
            );
        }

        return result;
    }

    // ========================================
    // 3. Story Cards
    // ========================================

    function getCards() {

        return $$("[data-story-card]");
    }

    // ========================================
    // 4. Search
    // ========================================

    function filterStories() {

        const keyword = search.value.trim().toLowerCase();

        const cards = getCards();

        let visibleCount = 0;

        cards.forEach(card => {

            const searchable = [

                card.dataset.title,
                card.dataset.author,
                card.dataset.genre,
                card.dataset.status

            ].join(" ").toLowerCase();

            const matches = searchable.includes(keyword);

            card.hidden = !matches;

            if (matches) visibleCount++;
        });

        $("#rldResults").textContent =

            `${visibleCount} ${visibleCount === 1
                ? "story"
                : "stories"}`;

        $("#rldEmpty").hidden =
            cards.length !== 0;

        $("#rldNoResults").hidden =
            cards.length === 0 || visibleCount !== 0;
    }

    search.addEventListener("input", filterStories);

    $("#rldClearSearch").addEventListener("click", () => {

        search.value = "";

        filterStories();

        search.focus();
    });

    // ========================================
    // 5. Sorting
    // ========================================

    function sortStories() {

        const cards = getCards();

        const mode = sort.value;

        cards.sort((a, b) => {

            let result = 0;

            switch (mode) {

                case "title":

                    result = a.dataset.title.localeCompare(
                        b.dataset.title
                    );

                    break;

                case "reads":

                    result =
                        Number(b.dataset.reads) -
                        Number(a.dataset.reads);

                    break;

                case "likes":

                    result =
                        Number(b.dataset.likes) -
                        Number(a.dataset.likes);

                    break;

                case "chapters":

                    result =
                        Number(b.dataset.chapters) -
                        Number(a.dataset.chapters);

                    break;

                default: {

                    const first = BigInt(a.dataset.updated);
                    const second = BigInt(b.dataset.updated);

                    result = first === second
                        ? 0
                        : second > first ? 1 : -1;

                    break;
                }
            }

            return result ||

                a.dataset.title.localeCompare(b.dataset.title) ||

                a.dataset.storyId.localeCompare(b.dataset.storyId);
        });

        cards.forEach(card => {

            storyList.appendChild(card);
        });

        filterStories();
    }

    sort.addEventListener("change", sortStories);

    // ========================================
    // 6. Update Statistics
    // ========================================

    function updateStatistics(serverCount) {

        const cards = getCards();

        const storyCount = Number.isInteger(serverCount)
            ? serverCount
            : cards.length;

        const chapters = cards.reduce((sum, card) => {

            return sum + Number(card.dataset.chapters || 0);

        }, 0);

        const reads = cards.reduce((sum, card) => {

            return sum + Number(card.dataset.reads || 0);

        }, 0);

        const likes = cards.reduce((sum, card) => {

            return sum + Number(card.dataset.likes || 0);

        }, 0);

        $("#rldHeaderCount").textContent = storyCount;

        $("#rldStoryCount").textContent =
            storyCount.toLocaleString();

        $("#rldChapterCount").textContent =
            chapters.toLocaleString();

        if ($("#rldReadCount")) $("#rldReadCount").textContent = reads.toLocaleString();

        if ($("#rldLikeCount")) $("#rldLikeCount").textContent = likes.toLocaleString();

        filterStories();
    }

    // ========================================
    // 7. Save Story to My Library
    // ========================================

    async function saveStory(card, button) {

        if (!card ||
            button.disabled ||
            card.dataset.saved === "true") {

            return;
        }

        const label = button.querySelector("[data-save-label]");

        button.disabled = true;

        label.textContent = "Saving...";

        try {

            const result = await post(

                page.dataset.saveUrl,

                {
                    storyId: card.dataset.storyId,
                    addToLibrary: true
                }
            );

            if (!result.isInMyLibrary) {

                throw new Error(
                    "The story could not be saved to My Library."
                );
            }

            card.dataset.saved = "true";

            button.classList.add("is-saved");

            label.textContent = "Saved";

            notify(

                "success",

                "Story saved",

                result.message || "Story added to My Library."
            );

        } catch (error) {

            label.textContent = "Save to Library";

            button.disabled = false;

            notify(

                "error",

                "Unable to save story",

                error.message
            );
        }
    }

    // ========================================
    // 8. Dialog Management
    // ========================================

    function openDialog(options) {

        if (isSubmitting || dialog.open) return;

        dialogState = options;

        dialogTitle.textContent = options.title;

        dialogDescription.textContent =
            options.description || "";

        dialogName.value = options.name || "";

        nameField.hidden = !options.requiresName;

        dialogName.required = Boolean(options.requiresName);

        dialogName.disabled = !options.requiresName;

        dialogError.hidden = true;

        dialogError.textContent = "";

        dialogSubmit.textContent =
            options.submitText || "Confirm";

        dialogSubmit.classList.toggle(
            "rl-btn-danger",
            Boolean(options.danger)
        );

        dialogSubmit.classList.toggle(
            "rl-btn-primary",
            !options.danger
        );

        dialog.showModal();

        if (options.requiresName) {

            dialogName.focus();

            dialogName.select();

        } else {

            dialog.querySelector("[data-close-dialog]")?.focus();
        }
    }

    function closeDialog() {

        if (!isSubmitting) {

            dialog.close();
        }
    }

    $$("[data-close-dialog]").forEach(button => {

        button.addEventListener("click", closeDialog);
    });

    dialog.addEventListener("cancel", event => {

        if (isSubmitting) event.preventDefault();
    });

    dialog.addEventListener("close", () => {

        dialogState = null;

        dialogError.hidden = true;
    });

    // ========================================
    // 9. Rename Reading List
    // ========================================

    function renameList() {

        if (isDefault) return;

        openDialog({

            type: "rename",

            title: "Rename Reading List",

            description:
                "Choose a new name for your collection.",

            name: page.dataset.listName,

            requiresName: true,

            submitText: "Save Changes"
        });
    }

    // ========================================
    // 10. Delete Reading List
    // ========================================

    function deleteList() {

        if (isDefault) return;

        openDialog({

            type: "delete",

            title: "Delete Reading List",

            description:

                `Delete "${page.dataset.listName}"? ` +

                "The collection and its story associations " +

                "will be removed. Original stories and " +

                "My Library will not be affected.",

            requiresName: false,

            danger: true,

            submitText: "Delete Reading List"
        });
    }

    // ========================================
    // 11. Remove Story
    // ========================================

    function removeStory(card) {

        if (!card) return;

        openDialog({

            type: "remove-story",

            card,

            storyId: card.dataset.storyId,

            title: "Remove Story",

            description:

                `Remove "${card.dataset.title}" from this reading list? ` +

                "The original story and your saved library " +

                "will not be affected.",

            requiresName: false,

            danger: true,

            submitText: "Remove Story"
        });
    }

    // ========================================
    // 12. Handle Dialog Submit
    // ========================================

    dialogForm.addEventListener("submit", async event => {

        event.preventDefault();

        if (isSubmitting || !dialogState) return;

        const state = dialogState;

        const name = dialogName.value.trim();

        if (state.requiresName && (!name || name.length > 100)) {

            dialogError.textContent =
                "Please enter a name between 1 and 100 characters.";

            dialogError.hidden = false;

            return;
        }

        isSubmitting = true;

        dialogSubmit.disabled = true;

        dialogName.disabled = true;

        dialogError.hidden = true;

        const originalText = dialogSubmit.textContent;

        dialogSubmit.textContent = "Please wait...";

        try {

            let result;

            switch (state.type) {

                case "rename":

                    result = await post(

                        page.dataset.editUrl,

                        {
                            id: readingListId,
                            name
                        }
                    );

                    page.dataset.listName = result.name;

                    $("#rldListName").textContent = result.name;

                    document.title = `${result.name} - RaW`;

                    break;

                case "delete": {

                    result = await post(

                        page.dataset.deleteUrl,

                        { id: readingListId }
                    );

                    const url = new URL(

                        page.dataset.libraryUrl,

                        window.location.origin
                    );

                    url.hash = "lists";

                    try { sessionStorage.setItem("rawLibraryNotice", result.message || "Reading list deleted successfully."); } catch (_) {}
                    window.location.assign(url.href);

                    return;
                }

                case "remove-story":

                    result = await post(

                        page.dataset.removeUrl,

                        {
                            readingListId,
                            storyId: state.storyId
                        }
                    );

                    state.card.remove();

                    updateStatistics(result.storyCount);

                    break;

                default:

                    throw new Error("Unknown action.");
            }

            dialog.close();

            notify(

                "success",

                "Reading list updated",

                result.message || "Changes saved successfully."
            );

        } catch (error) {

            dialogError.textContent = error.message;

            dialogError.hidden = false;
            notify("error", "Unable to complete action", error.message);

        } finally {

            isSubmitting = false;

            dialogSubmit.disabled = false;

            dialogName.disabled = !state.requiresName;

            dialogSubmit.textContent = originalText;
        }
    });

    // ========================================
    // 13. Event Delegation
    // ========================================

    page.addEventListener("click", event => {

        const button = event.target.closest("button");

        if (!button) return;

        const card = button.closest("[data-story-card]");

        if (button.hasAttribute("data-save-story")) {

            saveStory(card, button);

        } else if (button.hasAttribute("data-remove-story")) {

            removeStory(card);

        } else if (button.hasAttribute("data-rename-list")) {

            renameList();

        } else if (button.hasAttribute("data-delete-list")) {

            deleteList();
        }
    });

    // ========================================
    // 14. Image Fallback
    // ========================================

    $$("img[data-fallback]").forEach(img => {

        function applyFallback() {

            if (img.dataset.fallbackApplied === "true") {

                return;
            }

            img.dataset.fallbackApplied = "true";

            img.src = img.dataset.fallback;
        }

        img.addEventListener("error", applyFallback);

        if (img.complete && img.naturalWidth === 0) {

            applyFallback();
        }
    });

    // ========================================
    // 15. Initialize
    // ========================================

    filterStories();

})();
