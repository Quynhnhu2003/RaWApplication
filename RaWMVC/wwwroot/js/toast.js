
window.showToast = function (
    type = "success",
    title = "Success",
    message = "",
    duration = 4000
) {
    const container =
        document.getElementById("rawToastContainer");

    if (!container) return;

    const icons = {
        success: "fa-circle-check",
        error: "fa-circle-exclamation",
        warning: "fa-triangle-exclamation",
        info: "fa-circle-info"
    };

    if (!Object.hasOwn(icons, type)) {
        type = "info";
    }

    const toast = document.createElement("div");

    toast.className = `raw-toast ${type}`;

    toast.setAttribute(
        "role",
        type === "error" ? "alert" : "status"
    );

    toast.style.setProperty(
        "--toast-duration",
        `${duration}ms`
    );

    toast.innerHTML = `
        <div class="raw-toast-icon">
            <i class="fa-solid ${icons[type]}"></i>
        </div>

        <div class="raw-toast-content">
            <div class="raw-toast-title"></div>
            <div class="raw-toast-message"></div>
        </div>

        <button type="button"
                class="raw-toast-close"
                aria-label="Close notification">
            <i class="fa-solid fa-xmark"></i>
        </button>

        <div class="raw-toast-progress"></div>
    `;

    toast.querySelector(
        ".raw-toast-title"
    ).textContent = title;

    toast.querySelector(
        ".raw-toast-message"
    ).textContent = message;

    let timer;

    function removeToast() {
        if (toast.classList.contains("removing")) {
            return;
        }

        clearTimeout(timer);

        toast.classList.add("removing");

        setTimeout(() => {
            toast.remove();
        }, 250);
    }

    toast.querySelector(
        ".raw-toast-close"
    ).addEventListener("click", removeToast);

    container.appendChild(toast);

    timer = setTimeout(removeToast, duration);
};

document.addEventListener("DOMContentLoaded", function () {

    document.querySelectorAll(
        ".raw-toast-pending"
    ).forEach(function (item) {

        showToast(
            item.dataset.type,
            item.dataset.title,
            item.dataset.message
        );

        item.remove();
    });

});
