document.addEventListener("DOMContentLoaded", function () {

    const tagSearchInput =
        document.getElementById("tagSearchInput");

    const tagOptions =
        document.getElementById("tagOptions");

    const tagSelectedCount =
        document.getElementById("tagSelectedCount");

    const tagEmptyMessage =
        document.getElementById("tagEmptyMessage");

    if (!tagSearchInput || !tagOptions) {
        return;
    }

    const options =
        tagOptions.querySelectorAll(".raw-tag-option");

    function updateSelectedCount() {

        const selected = tagOptions.querySelectorAll(
            'input[name="tagIds"]:checked'
        ).length;

        if (tagSelectedCount) {
            tagSelectedCount.textContent =
                `${selected} selected`;
        }
    }

    function filterTags() {

        const keyword =
            tagSearchInput.value.trim().toLowerCase();

        let visibleCount = 0;

        options.forEach(option => {

            const tagName =
                (option.dataset.tagName || "").toLowerCase();

            const isVisible = tagName.includes(keyword);

            option.hidden = !isVisible;

            if (isVisible) {
                visibleCount++;
            }
        });

        if (tagEmptyMessage) {
            tagEmptyMessage.hidden = visibleCount !== 0;
        }
    }

    tagSearchInput.addEventListener("input", filterTags);

    tagSearchInput.addEventListener("keydown", function (event) {
        if (event.key === "Enter") {
            event.preventDefault();
        }
    });

    tagOptions.addEventListener("change", updateSelectedCount);

    updateSelectedCount();
    filterTags();
});