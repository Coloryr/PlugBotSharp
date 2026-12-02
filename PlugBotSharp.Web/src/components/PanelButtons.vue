<script setup>
import { ref } from 'vue'
import { api } from '../api'
import { notify } from '../toast'

const props = defineProps({
  // 组件 / 实例上报的按钮
  buttons: { type: Array, default: () => [] },
  // 接口前缀，例如 admin/components/qqproxy
  path: { type: String, required: true },
  // 其他操作正在进行时禁用
  busy: { type: String, default: '' }
})

const emit = defineEmits(['done'])

const running = ref('')

/**
 * 执行一个自定义按钮
 * @param {object} button 按钮
 */
async function run(button) {
  if (button.confirm && !confirm(button.description || `确定执行「${button.name}」？`)) {
    return
  }

  running.value = button.key

  try {
    const res = await api.post(props.path + '/panel/' + encodeURIComponent(button.key))
    notify(res.message || button.name + '完成', 'ok')
  } catch (e) {
    notify(button.name + '失败：' + e.message, 'bad')
  } finally {
    running.value = ''
    emit('done')
  }
}
</script>

<template>
  <div v-if="buttons.length" class="panel-buttons">
    <button
      v-for="button in buttons"
      :key="button.key"
      class="btn sm"
      :class="button.style"
      :title="button.description"
      :disabled="!!busy || !!running"
      @click="run(button)"
    >
      {{ button.name }}
    </button>
  </div>

  <span v-else class="muted">-</span>
</template>
