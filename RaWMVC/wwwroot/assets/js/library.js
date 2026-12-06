
(function () {
    "use strict";

    const page = document.getElementById("rawLibraryPage");

    if (!page) return;

    const $ = selector => page.querySelector(selector);
    const $$ = selector => Array.from(page.querySelectorAll(selector));

    const storyGrid = $("#rlStoryGrid");
    const listGrid = $("#rlListGrid");

    const storySearch = $("#rlStorySearch");
    const listSearch = $("#rlListSearch");

    const storySort = $("#rlStorySort");
    const listSort = $("#rlListSort");

    const dialog = $("#rlDialog");
    const dialogForm = $("#rlDialogForm");
    const dialogTitle = $("#rlDialogTitle");
    const dialogDescription = $("#rlDialogDescription");
    const dialogName = $("#rlDialogName");
    const dialogError = $("#rlDialogError");
    const dialogSubmit = $("#rlDialogSubmit");
    const nameField = $("#rlNameField");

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

        const announcement = $("#rlAnnouncement");
        if (!announcement) return;
        announcement.dataset.type = type;

        announcement.textContent = `${title}: ${message}`;

        clearTimeout(notificationTimer);

        notificationTimer = setTimeout(() => {

            announcement.textContent = "";

        }, 4000);
    }

    try {
        const message = sessionStorage.getItem("rawLibraryNotice");
        if (message) { sessionStorage.removeItem("rawLibraryNotice"); notify("success", "Library updated", message); }
    } catch (_) {}

    // ========================================
    // 2. Secure POST Requests
    // ========================================

    function getToken() {

        return $(
            '#rawLibraryToken input[name="__RequestVerificationToken"]'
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
                    : "Something went wrong. Please try again.")
            );
        }

        return result;
    }

    // ========================================
    // 3. Tabs
    // ========================================

    function activateTab(tabName) {

        const selected = tabName === "lists"
            ? "lists"
            : "stories";

        $$("[data-library-tab]").forEach(button => {

            const active =
                button.dataset.libraryTab === selected;

            button.classList.toggle("is-active", active);

            button.setAttribute(
                "aria-selected",
                String(active)
            );

            button.tabIndex = active ? 0 : -1;
        });

        $$("[data-library-panel]").forEach(panel => {

            panel.hidden =
                panel.dataset.libraryPanel !== selected;
        });

        const url = new URL(window.location.href);

        url.hash = selected;

        window.history.replaceState(
            null,
            "",
            url
        );
    }

    $$("[data-library-tab]").forEach(button => {

        button.addEventListener("click", () => {

            activateTab(button.dataset.libraryTab);
        });

        button.addEventListener("keydown", event => {

            if (!["ArrowLeft", "ArrowRight", "Home", "End"]
                .includes(event.key)) {

                return;
            }

            event.preventDefault();

            const tabs = $$("[data-library-tab]");

            const current = tabs.indexOf(button);

            let next;

            if (event.key === "Home") {

                next = 0;

            } else if (event.key === "End") {

                next = tabs.length - 1;

            } else {

                next = (
                    current +
                    (event.key === "ArrowRight" ? 1 : -1) +
                    tabs.length
                ) % tabs.length;
            }

            activateTab(tabs[next].dataset.libraryTab);

            tabs[next].focus();
        });
    });

    activateTab(
        window.location.hash === "#lists"
            ? "lists"
            : "stories"
    );

    // ========================================
    // 4. Story Search & Sorting
    // ========================================

    function getStoryCards() {

        return $$("[data-story-card]");
    }

    function filterStories() {

        const keyword =
            storySearch.value.trim().toLowerCase();

        const cards = getStoryCards();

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

        $("#rlStoryResults").textContent =

            `${visibleCount} ${visibleCount === 1
                ? "story"
                : "stories"}`;

        $("#rlStoriesEmpty").hidden =
            cards.length !== 0;

        $("#rlStoryNoResults").hidden =
            cards.length === 0 || visibleCount !== 0;
    }

    function sortStories() {

        const cards = getStoryCards();

        const mode = storySort.value;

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

                default:

                    // DateTime ticks are larger than safe JS integers.
                    const first = BigInt(a.dataset.updated);
                    const second = BigInt(b.dataset.updated);

                    result = first === second
                        ? 0
                        : second > first ? 1 : -1;
            }

            return result ||

                a.dataset.title.localeCompare(b.dataset.title) ||

                a.dataset.storyId.localeCompare(b.dataset.storyId);
        });

        cards.forEach(card => storyGrid.appendChild(card));

        filterStories();
    }

    storySearch.addEventListener("input", filterStories);

    storySort.addEventListener("change", sortStories);

    $("#rlClearStorySearch").addEventListener("click", () => {

        storySearch.value = "";

        filterStories();

        storySearch.focus();
    });

    // ========================================
    // 5. Reading List Search & Sorting
    // ========================================

    function getListCards() {

        return $$("[data-list-card]");
    }

    function filterLists() {

        const keyword =
            listSearch.value.trim().toLowerCase();

        let visibleCount = 0;

        getListCards().forEach(card => {

            const matches = card.dataset.listName
                .toLowerCase()
                .includes(keyword);

            card.hidden = !matches;

            if (matches) visibleCount++;
        });

        $("#rlListNoResults").hidden =
            !keyword || visibleCount > 0;

        const createCard = $(".rl-create-card");

        if (createCard) {

            createCard.hidden = Boolean(keyword);
        }
    }

    function sortLists() {

        const cards = getListCards();

        const mode = listSort.value;

        cards.sort((a, b) => {

            const defaultDifference =

                Number(b.dataset.isDefault === "true") -

                Number(a.dataset.isDefault === "true");

            if (defaultDifference !== 0) {

                return defaultDifference;
            }

            if (mode === "count") {

                const countDifference =

                    Number(b.dataset.listCount) -

                    Number(a.dataset.listCount);

                if (countDifference !== 0) {

                    return countDifference;
                }
            }

            return a.dataset.listName.localeCompare(
                b.dataset.listName
            );
        });

        const createCard = $(".rl-create-card");

        cards.forEach(card => {

            listGrid.insertBefore(card, createCard);
        });

        filterLists();
    }

    listSearch.addEventListener("input", filterLists);

    listSort.addEventListener("change", sortLists);

    // ========================================
    // 6. Statistics
    // ========================================

    function updateStoryCounts(serverCount) {

        const count = Number.isInteger(serverCount)

            ? serverCount

            : getStoryCards().length;

        if ($("#rlSavedCount")) $("#rlSavedCount").textContent = count;

        $("#rlStoriesTabCount").textContent = count;

        filterStories();
    }

    function updateListCounts() {

        const cards = getListCards();

        const customCount = cards.filter(card =>

            card.dataset.isDefault !== "true"

        ).length;

        if ($("#rlListCount")) $("#rlListCount").textContent = cards.length;

        $("#rlListsTabCount").textContent = cards.length;

        if ($("#rlCustomCount")) $("#rlCustomCount").textContent = customCount;

        filterLists();
    }

    // ========================================
    // 7. Dialog Management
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

        dialogError.textContent = "";

        dialogError.hidden = true;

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

        if (isSubmitting) return;

        dialog.close();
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
    // 8. Create Reading List
    // ========================================

    function createList() {

        openDialog({

            type: "create",

            title: "Create Reading List",

            description:
                "Give your new story collection a name.",

            requiresName: true,

            submitText: "Create Reading List"
        });
    }

    // ========================================
    // 9. Rename Reading List
    // ========================================

    function editList(card) {

        if (!card || card.dataset.isDefault === "true") {

            return;
        }

        openDialog({

            type: "edit",

            card,

            id: card.dataset.listId,

            name: card.dataset.listName,

            title: "Rename Reading List",

            description:
                "Choose a new name for this collection.",

            requiresName: true,

            submitText: "Save Changes"
        });
    }

    // ========================================
    // 10. Delete Reading List
    // ========================================

    function deleteList(card) {

        if (!card || card.dataset.isDefault === "true") {

            return;
        }

        openDialog({

            type: "delete",

            card,

            id: card.dataset.listId,

            title: "Delete Reading List",

            description:

                `Delete "${card.dataset.listName}"? ` +

                "The collection will be removed, but the " +

                "original stories and your saved library " +

                "will not be deleted.",

            requiresName: false,

            danger: true,

            submitText: "Delete Reading List"
        });
    }

    // ========================================
    // 11. Remove Saved Story
    // ========================================

    function removeStory(card) {

        if (!card) return;

        openDialog({

            type: "remove-story",

            card,

            id: card.dataset.storyId,

            title: "Remove Saved Story",

            description:

                `Remove "${card.dataset.title}" from My Library? ` +

                "You can save it again later. Your reading lists " +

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

                case "create":

                    result = await post(

                        page.dataset.createUrl,

                        { name }
                    );

                    // Reload to retrieve the new server-rendered list.
                    activateTab("lists");

                    try { sessionStorage.setItem("rawLibraryNotice", result.message || "Reading list created successfully."); } catch (_) {}
                    window.location.reload();

                    return;

                case "edit":

                    result = await post(

                        page.dataset.editUrl,

                        {
                            id: state.id,
                            name
                        }
                    );

                    state.card.dataset.listName = result.name;

                    state.card.querySelector(
                        ".rl-list-title"
                    ).textContent = result.name;

                    state.card.querySelector(
                        "[data-edit-list]"
                    )?.setAttribute(
                        "aria-label",
                        `Rename ${result.name}`
                    );

                    state.card.querySelector(
                        "[data-delete-list]"
                    )?.setAttribute(
                        "aria-label",
                        `Delete ${result.name}`
                    );

                    sortLists();

                    break;

                case "delete":

                    result = await post(

                        page.dataset.deleteUrl,

                        { id: state.id }
                    );

                    state.card.remove();

                    updateListCounts();

                    break;

                case "remove-story":

                    result = await post(

                        page.dataset.removeUrl,

                        { storyId: state.id }
                    );

                    state.card.remove();

                    updateStoryCounts(result.totalSavedStories);

                    break;

                default:

                    throw new Error("Unknown action.");
            }

            dialog.close();

            notify(

                "success",

                "Library updated",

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

        if (button.hasAttribute("data-create-list")) {

            createList();

        } else if (button.hasAttribute("data-edit-list")) {

            editList(button.closest("[data-list-card]"));

        } else if (button.hasAttribute("data-delete-list")) {

            deleteList(button.closest("[data-list-card]"));

        } else if (button.hasAttribute("data-remove-story")) {

            removeStory(button.closest("[data-story-card]"));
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

    filterLists();

})();
