
document.addEventListener("DOMContentLoaded", function () {

    const page = document.getElementById("rawStoryDetail");

    if (!page) return;

    const storyId = page.dataset.storyId;
    const libraryUrl = page.dataset.libraryUrl;
    const reportUrl = page.dataset.reportUrl;

    const libraryButton =
        document.getElementById("rawLibraryButton");

    const libraryIcon =
        document.getElementById("rawLibraryIcon");

    let isSaving = false;

    // ========================================
    // Global Toast
    // ========================================

    function notify(type, title, message) {
        if (typeof window.showToast === "function") {
            window.showToast(type, title, message, 4000);
        } else {
            console.error("Toast is unavailable:", message);
        }
    }

    // ========================================
    // Image fallback
    // ========================================

    page.querySelectorAll("img[data-fallback]")
        .forEach(function (img) {

            function applyFallback() {
                if (img.dataset.fallbackApplied === "true") {
                    return;
                }

                img.dataset.fallbackApplied = "true";

                img.src = img.dataset.fallback === "avatar"
                    ? page.dataset.avatarFallback
                    : page.dataset.coverFallback;
            }

            img.addEventListener("error", applyFallback);

            if (img.complete && img.naturalWidth === 0) {
                applyFallback();
            }
        });

    // ========================================
    // Chapter sorting
    // ========================================

    const sortButton =
        document.getElementById("rawChapterSort");

    const chapterList =
        document.getElementById("rawChapterList");

    let ascending = true;

    if (sortButton && chapterList) {
        sortButton.addEventListener("click", function () {

            ascending = !ascending;

            const rows = Array.from(
                chapterList.querySelectorAll(".raw-chapter-row")
            );

            rows.sort(function (a, b) {

                const first = Number(a.dataset.position);
                const second = Number(b.dataset.position);

                return ascending
                    ? first - second
                    : second - first;
            });

            const fragment = document.createDocumentFragment();

            rows.forEach(function (row) {
                fragment.appendChild(row);
            });

            chapterList.appendChild(fragment);

            sortButton.querySelector("span").textContent =
                ascending ? "Ascending" : "Descending";

            sortButton.querySelector("i").className =
                ascending
                    ? "fa-solid fa-arrow-down-wide-short"
                    : "fa-solid fa-arrow-up-wide-short";
        });
    }

    // ========================================
    // Update library state
    // ========================================

    function updateLibraryState(response) {

        const isInMyLibrary =
            response.isInMyLibrary === true;

        const savedReadingListIds = new Set(
            (response.savedReadingListIds || [])
                .map(id => String(id).toLowerCase())
        );

        // Main library button
        if (libraryButton && libraryIcon) {

            libraryButton.classList.toggle(
                "is-saved",
                isInMyLibrary
            );

            libraryIcon.className = isInMyLibrary
                ? "fa-solid fa-check"
                : "fa-solid fa-plus";
        }

        // Dropdown items
        page.querySelectorAll("[data-add-library]")
            .forEach(function (button) {

                const isMyLibrary =
                    button.dataset.libraryType === "my-library";

                const listId =
                    String(button.dataset.listId).toLowerCase();

                const isSaved = isMyLibrary
                    ? isInMyLibrary
                    : savedReadingListIds.has(listId);

                button.classList.toggle("is-saved", isSaved);

                button.dataset.saved = String(isSaved);
            });
    }

    // ========================================
    // Add story to library
    // ========================================

    page.querySelectorAll("[data-add-library]")
        .forEach(function (button) {

            button.addEventListener("click", function () {

                if (isSaving || button.disabled) return;

                const listName = button
                    .querySelector(".raw-library-name")
                    ?.textContent.trim() || "Library";

                if (button.dataset.saved === "true") {

                    notify(
                        "info",
                        "Already saved",
                        `This story is already in ${listName}.`
                    );

                    return;
                }

                isSaving = true;
                button.disabled = true;

                if (libraryIcon) {
                    libraryIcon.className =
                        "fa-solid fa-spinner fa-spin";
                }

                $.ajax({

                    url: libraryUrl,

                    type: "POST",

                    dataType: "json",

                    data: {
                        storyId: storyId,

                        addToLibrary:
                            button.dataset.libraryType === "my-library",

                        readingListId:
                            button.dataset.libraryType === "my-library"
                                ? ""
                                : button.dataset.listId,

                        __RequestVerificationToken:
                            document.querySelector(
                                '#rawLibraryToken input[name="__RequestVerificationToken"]'
                            )?.value
                    },

                    success: function (response) {

                        if (!response || response.success !== true) {

                            notify(
                                "error",
                                "Unable to save",
                                response?.message ||
                                "Please try again."
                            );

                            return;
                        }

                        // Update from actual database state
                        updateLibraryState(response);

                        if (response.alreadySaved) {

                            notify(
                                "info",
                                "Already saved",
                                response.message
                            );

                        } else {

                            notify(
                                "success",
                                "Success",
                                `Story added to ${listName}.`
                            );
                        }
                    },

                    error: function (xhr, textStatus, errorThrown) {

                        console.error("AddStory failed:", {
                            status: xhr.status,
                            statusText: xhr.statusText,
                            textStatus: textStatus,
                            errorThrown: errorThrown,
                            responseText: xhr.responseText,
                            responseJSON: xhr.responseJSON
                        });
                    
                        const message =
                            xhr.responseJSON?.message ||
                            "Failed to save the story. Please try again.";
                    
                        notify(
                            "error",
                            "Something went wrong",
                            message
                        );
                    },

                    complete: function () {

                        isSaving = false;
                        button.disabled = false;

                        if (libraryIcon && libraryButton) {

                            const isSaved =
                                libraryButton.classList
                                    .contains("is-saved");

                            libraryIcon.className = isSaved
                                ? "fa-solid fa-check"
                                : "fa-solid fa-plus";
                        }
                    }
                });
            });
        });

    // ========================================
    // Report story
    // ========================================

    const reportButton =
        document.getElementById("rawReportStory");

    if (reportButton) {

        reportButton.addEventListener("click", function () {

            if (reportButton.disabled) return;

            reportButton.disabled = true;

            $.ajax({
                type: "GET",
                url: reportUrl,
                data: {
                    storyId: storyId
                },
                success: function (data) {
                    openModal(data, modalSize.large);
                },

                error: function () {

                    notify(
                        "error",
                        "Something went wrong",
                        "Unable to load the report form."
                    );
                },

                complete: function () {
                    reportButton.disabled = false;
                }
            });
        });
    }
});
