// Vivox's WebGL plugin calls back into C# through Module["dynCall_" + signature] (e.g. dynCall_vi, dynCall_vd).
// Unity 6's Emscripten no longer exports those helpers, so the call throws and Vivox never reports
// "connected" / "joined" (voice chat silently stayed off in the browser). Recreate them from the wasm table.
mergeInto(LibraryManager.library, {
    LD_InstallDynCallShim__deps: ['$getWasmTableEntry'],
    LD_InstallDynCallShim: function () {
        var signatures = ['v', 'vi', 'vd', 'vii', 'vid', 'viii', 'i', 'ii', 'iii'];
        signatures.forEach(function (sig) {
            if (typeof Module['dynCall_' + sig] === 'function') return;
            Module['dynCall_' + sig] = function (ptr) {
                var fn = getWasmTableEntry(ptr);
                return fn.apply(null, Array.prototype.slice.call(arguments, 1));
            };
        });
    }
});

// Vivox Web only attaches the microphone if the page already holds a mic stream when the channel is joined: if the
// browser prompt is still open, the channel starts without a mic and Allow does not fix it ("can't talk").
// Ask for the mic first; C# waits for LD_MicState() before joining. 0 = asking, 1 = allowed, -1 = blocked/none.
mergeInto(LibraryManager.library, {
    LD_RequestMic: function () {
        if (window.__ldMicState === 1) return;
        window.__ldMicState = 0;
        if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) { window.__ldMicState = -1; return; }
        navigator.mediaDevices.getUserMedia({ audio: true, video: false })
            .then(function (stream) {
                // Permission is what matters; Vivox opens its own stream right after.
                stream.getTracks().forEach(function (t) { t.stop(); });
                window.__ldMicState = 1;
            })
            .catch(function (e) {
                console.log('[LD] Voice: microphone blocked', e && e.name);
                window.__ldMicState = -1;
            });
    },
    LD_MicState: function () {
        return typeof window.__ldMicState === 'number' ? window.__ldMicState : 0;
    },
    // Vivox joins a channel WITHOUT ANY AUDIO (not even hearing) when its own mic stream (Vivox.streamLocal) is not
    // ready yet: it opens that stream asynchronously after init. C# polls this before joining.
    // Returns 1 when Vivox holds a stream (the real mic, or a silent stand-in when the mic is blocked so the player
    // can still hear), 0 while it is still opening.
    LD_VivoxEnsureStream__deps: ['$Vivox'],
    LD_VivoxEnsureStream: function () {
        if (Vivox.streamLocal instanceof MediaStream) return 1;
        if (window.__ldMicState === 1) {
            if (!window.__ldStreamAsked) {
                window.__ldStreamAsked = true;
                navigator.mediaDevices.getUserMedia({ audio: true, video: false })
                    .then(function (s) { if (!(Vivox.streamLocal instanceof MediaStream)) Vivox.onGetUserMediaSuccess(s); })
                    .catch(function (e) { console.log('[LD] Voice: mic stream failed', e && e.name); window.__ldMicState = -1; })
                    .then(function () { window.__ldStreamAsked = false; });
            }
            return 0;
        }
        try {
            var Ctx = window.AudioContext || window.webkitAudioContext;
            var ctx = new Ctx();
            var dest = ctx.createMediaStreamDestination();
            Vivox.streamLocal = dest.stream;
            console.log('[LD] Voice: mic blocked, joining listen-only');
            return 1;
        } catch (e) {
            console.log('[LD] Voice: no silent stream', e);
            return 1;
        }
    }
});
