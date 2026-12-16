const notificationButton = document.getElementById("headerNotifications");

for (const form of document.querySelectorAll("[data-browser-push-logout]")) {
    form.addEventListener("submit", async event => {
        if (!("serviceWorker" in navigator)) return;
        event.preventDefault();
        if (form.dataset.pushLogoutPending === "true") return;
        form.dataset.pushLogoutPending = "true";
        try { sessionStorage.removeItem("hrm-push-prompt-deferred"); } catch { }
        try {
            await Promise.race([(async () => {
                const registration = await navigator.serviceWorker.getRegistration();
                if ('caches' in window) await caches.delete('hrm-push-owner');
                const subscription = await registration?.pushManager.getSubscription();
                if (subscription) {
                    const field = document.createElement("input");
                    field.type = "hidden";
                    field.name = "browserPushEndpoint";
                    field.value = subscription.endpoint;
                    form.append(field);
                    await subscription.unsubscribe();
                }
                for (const notification of await registration?.getNotifications() ?? []) notification.close();
            })(), new Promise(resolve => setTimeout(resolve, 2000))]);
        } catch { /* Server logout still revokes the supplied endpoint and session. */ }
        finally { HTMLFormElement.prototype.submit.call(form); }
    });
}

for (const form of document.querySelectorAll("[data-notification-actions]")) {
    form.addEventListener("submit", event => {
        if (event.submitter?.value === "delete" && !window.confirm("Xóa thông báo này khỏi danh sách của bạn?"))
            event.preventDefault();
    });
}

if (notificationButton) {
    const notificationMenu = notificationButton.nextElementSibling;

    function fitNotificationMenu() {
        const buttonRect = notificationButton.getBoundingClientRect();
        const buttonLeft = buttonRect.left;
        const viewportWidth = document.documentElement.clientWidth;
        const viewport = window.visualViewport;
        const visibleLeft = viewport?.offsetLeft || 0;
        const visibleWidth = viewport?.width || viewportWidth;
        const availableWidth = Math.max(0, visibleWidth - 16);
        const menuWidth = Math.min(28 * parseFloat(getComputedStyle(document.documentElement).fontSize), availableWidth);
        const left = Math.min(Math.max(buttonLeft, visibleLeft + 8), visibleLeft + visibleWidth - menuWidth - 8);
        notificationMenu.style.setProperty("--notification-viewport-width", `${availableWidth}px`);
        notificationMenu.style.setProperty("--notification-space-right", `${visibleLeft + visibleWidth - buttonLeft - 8}px`);
        notificationMenu.style.setProperty('--notification-horizontal-offset', `${left - notificationMenu.parentElement.getBoundingClientRect().left}px`);
        const visibleTop = viewport?.offsetTop || 0;
        const visibleHeight = viewport?.height || window.innerHeight;
        const top = Math.max(visibleTop + 8, buttonRect.bottom + 6);
        const bottomNav = document.querySelector('.mobile-bottom-nav')?.getBoundingClientRect();
        const bottomGap = bottomNav?.width && bottomNav.top < visibleTop + visibleHeight
            ? Math.max(8, visibleTop + visibleHeight - bottomNav.top + 8) : 8;
        notificationMenu.style.setProperty('--notification-mobile-top', `${top}px`);
        notificationMenu.style.setProperty('--notification-mobile-left', `${visibleLeft}px`);
        notificationMenu.style.setProperty('--notification-mobile-width', `${visibleWidth}px`);
        notificationMenu.style.setProperty('--notification-mobile-height', `${Math.max(0, visibleTop + visibleHeight - top - bottomGap)}px`);
    }

    notificationButton.addEventListener("show.bs.dropdown", () => {
        fitNotificationMenu(); document.body.classList.add('notification-menu-open');
    });
    notificationButton.addEventListener('hidden.bs.dropdown', () => document.body.classList.remove('notification-menu-open'));
    document.getElementById('notificationHeaderClose')?.addEventListener('click', () => {
        bootstrap.Dropdown.getOrCreateInstance(notificationButton).hide(); notificationButton.focus();
    });
    window.addEventListener("resize", fitNotificationMenu);
    window.visualViewport?.addEventListener('resize', fitNotificationMenu);
    window.visualViewport?.addEventListener('scroll', fitNotificationMenu);
}

const notificationPanel = document.getElementById("headerNotificationPanel");
const notificationStatus = document.getElementById("browserNotificationStatus");
const browserPushAvailable = notificationPanel?.dataset.browserPushEnabled !== "false";

if (notificationPanel) {
    const list = document.getElementById("notificationHeaderList");
    const badge = document.getElementById("notificationUnreadBadge");
    const readAll = document.getElementById("notificationReadAll");
    const headerStatus = document.getElementById("notificationHeaderStatus");
    const tabs = notificationPanel.querySelectorAll("[data-notification-tab]");
    let unread = false;
    let requestNumber = 0;
    let refreshing = false;
    let pendingList = false;
    let pollTimer;
    let marking = false;
    const mobileNotifications = document.querySelector('[data-mobile-notifications]');
    const mobileBadge = mobileNotifications?.querySelector('[data-mobile-unread]');
    function syncMobileBadge() {
        if (!mobileBadge) return;
        mobileBadge.hidden = badge.hidden;
        mobileBadge.textContent = badge.textContent;
        mobileNotifications.setAttribute("aria-label", notificationButton.getAttribute("aria-label"));
    }
    syncMobileBadge();

    async function refreshNotifications(announceError = false, readList = notificationButton.getAttribute("aria-expanded") === "true") {
        if (!navigator.onLine) {
            if (announceError) headerStatus.textContent = 'Mất kết nối mạng. Thông báo sẽ được cập nhật khi kết nối trở lại.';
            return;
        }
        if (refreshing) { pendingList ||= readList; return; }
        refreshing = true;
        const request = ++requestNumber;
        const url = new URL(readList ? notificationPanel.dataset.listUrl : notificationPanel.dataset.countUrl, location.origin);
        if (readList) url.searchParams.set("unread", String(unread));
        try {
            const response = await fetch(url, { cache: "no-store" });
            if (!response.ok || response.redirected) throw new Error();
            let fragment;
            let count;
            if (readList) {
                const html = new DOMParser().parseFromString(await response.text(), "text/html");
                fragment = html.querySelector("[data-notification-unread-count]");
                if (!fragment) throw new Error();
                count = Number(fragment.dataset.notificationUnreadCount);
            } else {
                count = await response.json();
            }
            if (request !== requestNumber) return;

            badge.hidden = count === 0;
            badge.textContent = count > 99 ? "99+" : String(count);
            notificationButton.setAttribute("aria-label", `Thông báo, ${count} chưa đọc`);
            syncMobileBadge();
            readAll.querySelector("button").disabled = marking || count === 0;
            if (fragment && (!list.contains(document.activeElement) || announceError))
                list.replaceChildren(fragment);
            headerStatus.textContent = "";
        } catch {
            if (announceError && request === requestNumber)
                headerStatus.textContent = "Chưa thể tải thông báo.";
        } finally {
            if (request === requestNumber) refreshing = false;
            if (pendingList && !document.hidden && navigator.onLine) {
                pendingList = false;
                void refreshNotifications(false, true);
            }
        }
    }

    for (const tab of tabs) {
        tab.addEventListener("click", () => {
            unread = tab.dataset.notificationTab === "unread";
            for (const button of tabs) {
                button.setAttribute("aria-pressed", String(button === tab));
                button.classList.toggle("btn-danger", button === tab);
                button.classList.toggle("btn-outline-danger", button !== tab);
            }
            refreshNotifications(true);
        });
    }

    readAll.addEventListener("submit", async event => {
        event.preventDefault();
        if (marking) return;
        marking = true;
        readAll.querySelector("button").disabled = true;
        try {
            const fields = new FormData(readAll);
            fields.set("header", "true");
            const response = await fetch(readAll.action, { method: "POST", body: fields });
            if (!response.ok || response.redirected) throw new Error();
            marking = false;
            await refreshNotifications(true);
        } catch {
            marking = false;
            readAll.querySelector("button").disabled = false;
            headerStatus.textContent = "Chưa thể đánh dấu tất cả đã đọc.";
        }
    });

    notificationButton.addEventListener("show.bs.dropdown", () => refreshNotifications(true, true));
    function schedulePolling() {
        clearInterval(pollTimer);
        if (!document.hidden && navigator.onLine)
            pollTimer = window.setInterval(() => refreshNotifications(), 60000);
    }
    document.addEventListener('visibilitychange', () => {
        schedulePolling();
        if (!document.hidden && navigator.onLine) void refreshNotifications();
    });
    window.addEventListener('offline', schedulePolling);
    window.addEventListener('online', () => { schedulePolling(); void refreshNotifications(); });
    document.addEventListener('notifications-changed', () => refreshNotifications());
    navigator.serviceWorker?.addEventListener('message', event => {
        if (event.data?.type === 'notifications-updated' && !document.hidden) void refreshNotifications();
    });
    schedulePolling();
}

if (notificationPanel && browserPushAvailable && window.isSecureContext && "Notification" in window &&
    "serviceWorker" in navigator && "PushManager" in window) {
    const consent = document.getElementById("browserNotificationConsent");
    const allow = document.getElementById("browserNotificationAllow");
    const later = document.getElementById("browserNotificationLater");
    const status = notificationStatus;
    const token = notificationPanel.querySelector('input[name="__RequestVerificationToken"]');
    let enabled = false;
    let registration;
    let subscription;
    let key;
    let initializing = false;
    const deliveryEnabled = notificationPanel.dataset.browserPushDeliveryEnabled !== "false";
    const contactConfigured = notificationPanel.dataset.browserPushContactConfigured !== "false";

    async function updateSubscription(subscription, nextState) {
        const fields = new URLSearchParams({
            endpoint: subscription.endpoint,
            [token.name]: token.value
        });
        const keys = subscription.toJSON?.().keys;
        if (keys?.p256dh && keys?.auth) { fields.set('p256dh',keys.p256dh);fields.set('auth',keys.auth); }
        if (typeof nextState === "boolean") fields.set("enabled", String(nextState));

        const response = await fetch(notificationPanel.dataset.subscriptionUrl, {
            method: "POST",
            body: fields
        });
        if (response.redirected || response.status === 401 || response.status === 403)
            throw new Error("Phiên đăng nhập đã hết hạn. Hãy đăng nhập lại.");
        if (!response.ok)
            throw new Error(`Máy chủ chưa lưu được đăng ký thông báo (HTTP ${response.status}).`);

        const subscribed = await response.json();
        if (subscribed && notificationPanel.dataset.browserPushUserId && 'caches' in window) {
            const cache=await caches.open('hrm-push-owner');
            await cache.put(new URL('push-owner',registration.scope).href,new Response(notificationPanel.dataset.browserPushUserId));
        }
        return subscribed;
    }

    function updateControls() {
        status.textContent = Notification.permission === "denied"
            ? "Thông báo đang bị chặn trong cài đặt trình duyệt hoặc thiết bị."
            : enabled && !deliveryEnabled ? "Máy chủ hiện đang tắt gửi thông báo đẩy; thông báo trong chuông vẫn hoạt động."
            : enabled && !contactConfigured ? "Máy chủ chưa có cấu hình Web Push hợp lệ để gửi đến iPhone."
            : "";
    }

    async function enablePush() {
        if (Notification.permission !== "granted" && await Notification.requestPermission() !== "granted")
            throw new Error("Chưa được cho phép nhận thông báo trên thiết bị này.");
        const currentKey = subscription?.options.applicationServerKey;
        if (subscription && (!currentKey || new Uint8Array(currentKey).toString() !== key.toString())) {
            await subscription.unsubscribe();
            subscription = null;
        }

        subscription ??= await registration.pushManager.subscribe({
            userVisibleOnly: true,
            applicationServerKey: key
        });
        return await updateSubscription(subscription, true);
    }

    function deferPermission() {
        consent?.close();
        try { sessionStorage.setItem("hrm-push-prompt-deferred", "true"); } catch { }
    }
    later?.addEventListener("click", deferPermission);
    consent?.addEventListener("cancel", deferPermission);
    allow?.addEventListener("click", async () => {
        consent.close();
        allow.disabled = true;
        try {
            // The permission call begins directly inside this user gesture (required by iOS).
            enabled = await enablePush();
            updateControls();
        } catch (error) {
            updateControls();
            if (Notification.permission !== "denied") status.textContent = error.message || "Chưa thể đăng ký thông báo.";
        } finally { allow.disabled = false; }
    });

    async function initializePush() {
        if (initializing || key && enabled) {
            if (key) updateControls();
            return;
        }
        if (Notification.permission === "denied") {
            updateControls();
            return;
        }

        initializing = true;
        status.textContent = "Đang kiểm tra thông báo trình duyệt…";
        try {
            const response = await fetch(notificationPanel.dataset.keyUrl, { cache: "no-store" });
            if (response.redirected) throw new Error("Phiên đăng nhập đã hết hạn. Hãy đăng nhập lại.");
            if (!response.ok)
                throw new Error(`Không lấy được khóa Web Push (HTTP ${response.status}).`);
            const base64 = (await response.text()).replace(/-/g, "+").replace(/_/g, "/");

            const workerUrl=new URL(notificationPanel.dataset.workerUrl,location.href);
            workerUrl.searchParams.set('v','summary-1');
            await navigator.serviceWorker.register(workerUrl.href, { updateViaCache: "none" });
            let readyTimeout;
            try {
                registration = await Promise.race([navigator.serviceWorker.ready,
                    new Promise((_, reject) => { readyTimeout = setTimeout(() => reject(new Error("Chưa khởi tạo được dịch vụ thông báo. Hãy đóng rồi mở lại ứng dụng từ Màn hình chính.")), 15000); })]);
            } finally { clearTimeout(readyTimeout); }
            subscription = await registration.pushManager.getSubscription();
            key = Uint8Array.from(atob(base64), character => character.charCodeAt(0));
            const subscriptionKey = subscription?.options.applicationServerKey;
            if (subscription && (!subscriptionKey || new Uint8Array(subscriptionKey).toString() !== key.toString())) {
                await subscription.unsubscribe();
                subscription = null;
            }
            enabled = !!subscription && await updateSubscription(subscription);
            if (!enabled && Notification.permission === "granted") {
                if (subscription) { await subscription.unsubscribe(); subscription=null; }
                for (const notification of await registration.getNotifications()) notification.close();
                enabled = await enablePush();
            }
            updateControls();
            let deferred = false;
            try { deferred = sessionStorage.getItem("hrm-push-prompt-deferred") === "true"; } catch { }
            if (Notification.permission === "default" && !deferred && consent && !consent.open) consent.showModal();
        } catch (error) {
            // A device whose account binding could not be confirmed must not keep
            // receiving pushes for its previous account. Retry on the next load.
            if (subscription && !enabled) {
                try { await subscription.unsubscribe(); subscription = null; } catch { }
            }
            key = null;
            status.textContent = error instanceof DOMException
                ? `Không khởi tạo được Web Push (${error.name}).`
                : error.message || "Chưa kiểm tra được đăng ký thông báo.";
        } finally {
            initializing = false;
        }
    }
    notificationButton.addEventListener("show.bs.dropdown", () => initializePush());
    // Authenticated pages bind existing subscriptions or offer first-use consent.
    void initializePush();
} else if (notificationStatus) {
    notificationStatus.textContent = !browserPushAvailable
        ? "Thông báo trình duyệt hiện đang tắt."
        : window.isSecureContext
        ? "Trình duyệt hoặc chế độ hiện tại chưa hỗ trợ Web Push."
        : "Mở ứng dụng qua HTTPS để bật thông báo trình duyệt.";
}
