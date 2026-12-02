<script setup>
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { api } from '../api'

const props = defineProps({
  // 组件返回的 HTML 片段
  html: { type: String, required: true },
  // 面板接口前缀：admin/instances/{uuid}
  path: { type: String, required: true }
})

const frame = ref(null)
const height = ref(320)

/**
 * 包一层完整文档，注入和宿主通信的小脚本
 */
const srcdoc = computed(() => `<!doctype html>
<html>
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width, initial-scale=1" />
<style>
  html, body { margin: 0; padding: 0; background: transparent; }
  body {
    font: 13px/1.55 system-ui, -apple-system, "Segoe UI", "Microsoft YaHei", sans-serif;
    color: #1f2937;
    overflow: hidden;
  }
  * { box-sizing: border-box; }
  button { font: inherit; }
</style>
</head>
<body>
${props.html}
<script>
(function () {
  var seq = 0;
  var pending = new Map();

  window.panelAction = function (key, argument) {
    return new Promise(function (resolve, reject) {
      var id = 'a' + (++seq) + '-' + Date.now();
      pending.set(id, { resolve: resolve, reject: reject });
      parent.postMessage({ type: 'panel-action', id: id, key: key, argument: argument === undefined ? null : argument }, '*');
    });
  };

  window.addEventListener('message', function (event) {
    var msg = event.data || {};
    if (msg.type !== 'panel-result') return;
    var item = pending.get(msg.id);
    if (!item) return;
    pending.delete(msg.id);
    if (msg.ok) item.resolve(msg);
    else item.reject(new Error(msg.message || '操作失败'));
  });

  function sendHeight() {
    var h = Math.max(document.body.scrollHeight, document.documentElement.scrollHeight);
    parent.postMessage({ type: 'panel-height', height: h + 8 }, '*');
  }

  window.addEventListener('load', sendHeight);
  if (window.ResizeObserver) new ResizeObserver(sendHeight).observe(document.body);
})();
<\/script>
</body>
</html>`)

async function onMessage(event) {
  if (!frame.value || event.source !== frame.value.contentWindow) {
    return
  }

  const message = event.data || {}

  if (message.type === 'panel-height') {
    const value = Number(message.height)

    if (Number.isFinite(value)) {
      height.value = Math.min(Math.max(value, 160), 2400)
    }

    return
  }

  if (message.type !== 'panel-action') {
    return
  }

  try {
    const res = await api.post(
      props.path + '/panel/' + encodeURIComponent(message.key),
      message.argument ?? {}
    )

    frame.value.contentWindow.postMessage(
      { type: 'panel-result', id: message.id, ok: true, message: res.message || '', data: res.data },
      '*'
    )
  } catch (e) {
    frame.value.contentWindow.postMessage(
      { type: 'panel-result', id: message.id, ok: false, message: e.message },
      '*'
    )
  }
}

onMounted(() => window.addEventListener('message', onMessage))
onBeforeUnmount(() => window.removeEventListener('message', onMessage))
</script>

<template>
  <iframe
    ref="frame"
    class="panel-frame"
    :srcdoc="srcdoc"
    :style="{ height: height + 'px' }"
    sandbox="allow-scripts allow-forms"
    referrerpolicy="no-referrer"
  ></iframe>
</template>
