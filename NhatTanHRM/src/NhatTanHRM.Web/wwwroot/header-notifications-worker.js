self.addEventListener("install", event => {
    event.waitUntil(self.skipWaiting());
});
self.addEventListener("activate", event => event.waitUntil(self.clients.claim()));

self.addEventListener("push", event => {
    event.waitUntil((async () => {
        let payload;
        try { payload = event.data?.json(); } catch { }
        if (payload?.userId) {
            const cache=await caches.open('hrm-push-owner');
            const owner=await cache.match(new URL('push-owner',self.registration.scope).href);
            if (!owner || await owner.text() !== payload.userId) return;
        }
        let target = new URL("Notifications", self.registration.scope);
        if (payload?.url) {
            const candidate=new URL(payload.url,self.registration.scope);
            if(candidate.origin===self.location.origin)target=candidate;
        }
        const url=target.href;
        await self.registration.showNotification(payload?.title || "Nhật Tân Group", {
            body: payload?.body || "Bạn có thông báo mới. Mở trung tâm thông báo để xem chi tiết.",
            tag: "quan-ly-nhan-su",
            data: { url }
        });
        const windows = await self.clients.matchAll({ type: "window", includeUncontrolled: true });
        for (const client of windows)
            client.postMessage({ type: "notifications-updated" });
    })());
});

self.addEventListener("notificationclick", event => {
    event.notification.close();
    const target = new URL(event.notification.data?.url ?? self.registration.scope, self.registration.scope);
    if (target.origin !== self.location.origin) return;

    event.waitUntil((async () => {
        const windows = await self.clients.matchAll({ type: "window", includeUncontrolled: true });
        const existing = windows.find(client => new URL(client.url).origin === target.origin);
        if (existing) {
            await existing.focus();
            if (existing.url !== target.href) await existing.navigate(target.href);
        } else {
            await self.clients.openWindow(target.href);
        }
    })());
});
