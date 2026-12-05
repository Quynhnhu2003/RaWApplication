document.addEventListener("DOMContentLoaded", function () {

    const searchForm =
        document.getElementById("searchForm");

    const inputSearch =
        document.getElementById("inputSearch");

    const suggestions =
        document.getElementById("divSearchResult");

    // Avatar fallback

    document.querySelectorAll(".raw-nav-avatar")
        .forEach(avatar => {

            function useFallback() {

                const fallback = avatar.dataset.fallback;

                if (fallback && avatar.getAttribute("src") !== fallback) {
                    avatar.src = fallback;
                }
            }

            avatar.addEventListener("error", useFallback);

            if (avatar.complete && avatar.naturalWidth === 0) {
                useFallback();
            }
        });

    if (!searchForm || !inputSearch || !suggestions) {
        return;
    }

    let debounceTimer = null;
    let requestController = null;

    const debounceDelay = 300;

    function cancelPendingSearch() {

        clearTimeout(debounceTimer);

        if (requestController) {
            requestController.abort();
            requestController = null;
        }
    }

    function hideSuggestions() {

        cancelPendingSearch();

        suggestions.hidden = true;
        suggestions.replaceChildren();
    }

    function showMessage(message) {

        suggestions.replaceChildren();

        const paragraph = document.createElement("p");

        paragraph.className = "raw-suggestion-message";
        paragraph.textContent = message;

        suggestions.appendChild(paragraph);
        suggestions.hidden = false;
    }

    function createSearchUrl(query) {

        const url = new URL(
            searchForm.action,
            window.location.origin
        );

        url.searchParams.set("query", query);

        return url.toString();
    }

    function createStoryUrl(storyId) {

        const url = new URL(
            searchForm.dataset.detailUrl,
            window.location.origin
        );

        url.searchParams.set("idStory", storyId);

        return url.toString();
    }

    function renderSuggestions(stories, query) {

        suggestions.replaceChildren();

        if (!stories.length) {

            showMessage("No matching stories found.");

        } else {

            const heading = document.createElement("div");

            heading.className = "raw-suggestion-heading";
            heading.textContent = "Suggested stories";

            suggestions.appendChild(heading);

            stories.forEach(story => {

                const link = document.createElement("a");

                link.className = "raw-suggestion-item";

                link.href = createStoryUrl(story.storyId);

                const icon = document.createElement("i");

                icon.className = "fa-solid fa-book-open";
                icon.setAttribute("aria-hidden", "true");

                const content = document.createElement("div");

                content.className = "raw-suggestion-content";

                const title = document.createElement("span");

                title.className = "raw-suggestion-title";
                title.textContent = story.storyTitle;

                const meta = document.createElement("span");

                meta.className = "raw-suggestion-meta";

                meta.textContent = [
                    story.username,
                    story.genreName
                ].filter(Boolean).join(" · ");

                content.append(title, meta);

                link.append(icon, content);

                suggestions.appendChild(link);
            });
        }

        const viewAll = document.createElement("a");

        viewAll.className = "raw-suggestion-all";

        viewAll.href = createSearchUrl(query);

        viewAll.textContent = "View all results";

        suggestions.appendChild(viewAll);

        suggestions.hidden = false;
    }

    async function fetchSuggestions(query) {

        const controller = new AbortController();

        requestController = controller;

        showMessage("Searching...");

        try {

            const url = new URL(
                searchForm.dataset.suggestUrl,
                window.location.origin
            );

            url.searchParams.set("textSearch", query);

            const response = await fetch(url, {
                signal: controller.signal,
                headers: {
                    "Accept": "application/json"
                }
            });

            if (!response.ok) {
                throw new Error("Search request failed");
            }

            const stories = await response.json();

            if (
                controller.signal.aborted ||
                inputSearch.value.trim() !== query
            ) {
                return;
            }

            renderSuggestions(stories, query);

        } catch (error) {

            if (error.name === "AbortError") {
                return;
            }

            console.error("Search error:", error);

            if (!controller.signal.aborted) {
                showMessage("Unable to load suggestions.");
            }

        } finally {

            if (requestController === controller) {
                requestController = null;
            }
        }
    }

    function scheduleSearch() {

        cancelPendingSearch();

        const query = inputSearch.value.trim();

        suggestions.hidden = true;
        suggestions.replaceChildren();

        if (query.length < 2) {
            return;
        }

        debounceTimer = setTimeout(function () {

            fetchSuggestions(query);

        }, debounceDelay);
    }

    // Search while typing

    inputSearch.addEventListener("input", scheduleSearch);

    // Show suggestions again when focusing

    inputSearch.addEventListener("focus", scheduleSearch);

    // Submit form

    searchForm.addEventListener("submit", function () {

        inputSearch.value = inputSearch.value.trim();

        hideSuggestions();

        // Allow the native GET form submission.
    });

    // Escape closes suggestions

    document.addEventListener("keydown", function (event) {

        if (event.key === "Escape") {
            hideSuggestions();
        }
    });

    // Close when clicking outside

    document.addEventListener("click", function (event) {

        if (
            !searchForm.contains(event.target) &&
            !suggestions.contains(event.target)
        ) {
            hideSuggestions();
        }
    });

});