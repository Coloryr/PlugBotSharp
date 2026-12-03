<script setup>
import { computed, ref, watch } from 'vue'
import { api } from '../api'
import { notify } from '../toast'
import PanelHost from './PanelHost.vue'

const props = defineProps({
  kind: { type: String, required: true },
  id: { type: String, required: true }
})

const typeName = {
  int: '整数',
  short: '短整数',
  ushort: '无符号短整数',
  uint: '无符号整数',
  long: '长整数',
  ulong: '无符号长整数',
  float: '小数',
  double: '双精度小数',
  bool: '开关',
  string: '文本',
  list: '列表',
  kv: '键值',
  enum: '单选'
}

const integerTypes = ['int', 'short', 'ushort', 'uint', 'long', 'ulong']
const decimalTypes = ['float', 'double']

const items = ref([])
const panelViews = ref([])
const activeTab = ref('config')
const loading = ref(false)
const busy = ref(false)
const error = ref('')
const title = ref('设置')
const subtitle = ref('')

function isInteger(type) {
  return integerTypes.includes(type)
}

function isDecimal(type) {
  return decimalTypes.includes(type)
}

/**
 * 配置接口路径
 */
function configPath() {
  return props.kind === 'component'
    ? `admin/components/${encodeURIComponent(props.id)}/config`
    : `admin/instances/${encodeURIComponent(props.id)}/config`
}

/**
 * 自定义面板接口路径
 */
function panelPath() {
  return props.kind === 'component'
    ? `admin/components/${encodeURIComponent(props.id)}`
    : `admin/instances/${encodeURIComponent(props.id)}`
}

/**
 * 拉自定义面板，没有就隐藏
 */
async function loadPanel() {
  panelViews.value = []

  try {
    const res = await api.get(panelPath() + '/panel')
    panelViews.value = res.data || []
  } catch {
    // 没有自定义面板
  }
}

/**
 * 当前选中的自定义面板下标，-1 表示配置 tab
 */
const activePanelIndex = computed(() => {
  if (!activeTab.value.startsWith('panel-')) {
    return -1
  }

  const index = Number(activeTab.value.slice(6))

  return Number.isInteger(index) && index >= 0 && index < panelViews.value.length ? index : -1
})

/**
 * 保存后重载用的路径
 */
function reloadPath() {
  return props.kind === 'component'
    ? `admin/components/${encodeURIComponent(props.id)}/reload`
    : `admin/instances/${encodeURIComponent(props.id)}/reload`
}

/**
 * 读目标名称：组件用组件列表，实例用实例列表
 */
async function loadTarget() {
  try {
    if (props.kind === 'component') {
      const res = await api.get('admin/components')
      const item = (res.data || []).find(x => x.id === props.id)

      title.value = item ? '组件设置 · ' + (item.name || item.id) : '组件设置'
      subtitle.value = `${item?.name || props.id}（${props.id}）`
    } else {
      const res = await api.get('admin/instances')
      const item = (res.data || []).find(x => x.uuid === props.id)

      title.value = item ? '实例设置 · ' + (item.name || '未命名') : '实例设置'
      subtitle.value = `${item?.name || '未命名'}（${props.id}） · ${item?.proxy || ''}`
    }
  } catch {
    title.value = props.kind === 'component' ? '组件设置' : '实例设置'
    subtitle.value = props.id
  }
}

/**
 * 拉配置项
 */
async function load() {
  loading.value = true
  error.value = ''
  items.value = []

  try {
    const res = await api.get(configPath())
    items.value = Object.entries(res.data || {}).map(([key, item]) => toEditable(key, item))
  } catch (e) {
    error.value = e.message
  } finally {
    loading.value = false
  }
}

/**
 * 服务端返回的配置项转成表单能编辑的结构
 */
function toEditable(key, item) {
  const one = { ...item, key: item.key || key }

  if (one.type === 'list') {
    one.text = (one.value || []).join('\n')
  }

  if (one.type === 'kv') {
    one.rows = Object.entries(one.value || {}).map(([k, v]) => ({ k, v }))
  }

  return one
}

function hasRange(item) {
  return typeof item.max === 'number' && item.max > item.min
}

function clamp(value, item) {
  if (!hasRange(item)) {
    return value
  }

  return Math.min(Math.max(value, item.min), item.max)
}

function valueOf(item) {
  if (isInteger(item.type)) {
    const num = Number(item.value)
    return clamp(Number.isFinite(num) ? Math.trunc(num) : 0, item)
  }

  if (isDecimal(item.type)) {
    const num = Number(item.value)
    return clamp(Number.isFinite(num) ? num : 0, item)
  }

  switch (item.type) {
    case 'bool':
      return !!item.value
    case 'string':
    case 'enum':
      return String(item.value ?? '')
    case 'list': {
      const list = String(item.text ?? '')
        .split('\n')
        .map(x => x.trim())
        .filter(Boolean)

      return item.maxCount > 0 ? list.slice(0, item.maxCount) : list
    }
    case 'kv':
      return item.rows.reduce((acc, row) => {
        const key = String(row.k ?? '').trim()

        if (key) {
          acc[key] = String(row.v ?? '')
        }

        return acc
      }, {})
    default:
      return item.value
  }
}

function buildBody() {
  const body = {}

  for (const item of items.value) {
    const { text, rows, ...rest } = item
    body[item.key] = { ...rest, value: valueOf(item) }
  }

  return body
}

function reset(item) {
  item.value = item.default

  if (item.type === 'list') {
    item.text = (item.default || []).join('\n')
  }

  if (item.type === 'kv') {
    item.rows = Object.entries(item.default || {}).map(([k, v]) => ({ k, v }))
  }
}

function optionLabel(value) {
  return value === '' ? '（不使用）' : value
}

function addRow(item) {
  item.rows.push({ k: '', v: '' })
}

function removeRow(item, index) {
  item.rows.splice(index, 1)
}

function defaultText(item) {
  if (item.type === 'bool') {
    return item.default ? '开启' : '关闭'
  }

  if (item.type === 'list') {
    return (item.default || []).join(' / ') || '空'
  }

  if (item.type === 'kv') {
    return Object.keys(item.default || {}).length + ' 项'
  }

  return item.default === undefined || item.default === null || item.default === '' ? '空' : String(item.default)
}

function hintOf(item) {
  const parts = []

  if ((isInteger(item.type) || isDecimal(item.type)) && hasRange(item)) {
    parts.push(`范围 ${item.min} ~ ${item.max}`)
  }

  if (item.type === 'string' && item.maxLength > 0) {
    parts.push(`最多 ${item.maxLength} 个字符`)
  }

  if (item.type === 'list' && item.maxCount > 0) {
    parts.push(`最多 ${item.maxCount} 项`)
  }

  parts.push('默认 ' + defaultText(item))

  return parts.join(' · ')
}

/**
 * 保存并重载
 */
async function save() {
  busy.value = true
  error.value = ''

  try {
    const res = await api.post(configPath(), buildBody())

    try {
      const reloaded = await api.post(reloadPath())
      notify(reloaded.message || '配置已保存并重载', 'ok')
    } catch (e) {
      notify('配置已保存，但重载失败：' + e.message, 'warn')
    }

    if (res.data === null || res.ok) {
      // 保存成功，重新读一遍，服务端可能会补默认值
      await load()
    }
  } catch (e) {
    error.value = e.message
  } finally {
    busy.value = false
  }
}

/**
 * 返回列表页
 */
function back() {
  location.hash = props.kind === 'component' ? 'components' : 'instances'
}

watch(
  () => [props.kind, props.id],
  async () => {
    items.value = []
    panelViews.value = []
    activeTab.value = 'config'
    await Promise.all([loadTarget(), load(), loadPanel()])
  },
  { immediate: true }
)
</script>

<template>
  <div class="config-head">
    <button class="btn ghost" @click="back">← 返回{{ kind === 'component' ? '组件' : '实例' }}列表</button>
    <span class="spacer" />
    <button v-if="activeTab === 'config'" class="btn" :disabled="busy || loading" @click="load">重新读取</button>
    <button
      v-if="activeTab === 'config'"
      class="btn primary"
      :disabled="busy || loading || items.length === 0"
      @click="save"
    >
      {{ busy ? '保存中…' : '保存配置' }}
    </button>
  </div>

  <section class="section">
    <header class="config-title">
      <h2>{{ title }}</h2>
      <p class="meta">{{ subtitle }}</p>
    </header>

    <nav class="settings-tabs">
      <button
        class="settings-tab"
        :class="{ active: activeTab === 'config' }"
        @click="activeTab = 'config'"
      >
        配置
      </button>
      <button
        v-for="(view, index) in panelViews"
        :key="index"
        class="settings-tab"
        :class="{ active: activeTab === 'panel-' + index }"
        @click="activeTab = 'panel-' + index"
      >
        {{ view.title || '面板 ' + (index + 1) }}
      </button>
    </nav>

    <template v-if="activeTab === 'config'">
    <p v-if="loading" class="empty">加载中…</p>
    <p v-else-if="error && items.length === 0" class="error">{{ error }}</p>
    <p v-else-if="items.length === 0" class="empty">这个对象没有提供配置项</p>

    <div v-else class="cfg cfg-page">
      <div v-for="item in items" :key="item.key" class="cfg-item">
        <div class="cfg-head">
          <span class="key mono">{{ item.key }}</span>
          <span class="tag">{{ typeName[item.type] || item.type }}</span>
          <button class="btn ghost sm" :disabled="busy" @click="reset(item)">恢复默认</button>
        </div>

        <p v-if="item.description" class="cfg-desc">{{ item.description }}</p>

        <input
          v-if="isInteger(item.type)"
          v-model.number="item.value"
          type="number"
          step="1"
          :min="item.min"
          :max="item.max"
          :placeholder="item.placeholder || undefined"
        />
        <input
          v-else-if="isDecimal(item.type)"
          v-model.number="item.value"
          type="number"
          step="0.01"
          :min="item.min"
          :max="item.max"
          :placeholder="item.placeholder || undefined"
        />
        <label v-else-if="item.type === 'bool'" class="switch">
          <input v-model="item.value" type="checkbox" />
          <span class="track"><span class="thumb" /></span>
          <span class="switch-text">{{ item.value ? '开启' : '关闭' }}</span>
        </label>
        <select v-else-if="item.type === 'enum'" v-model="item.value">
          <option v-for="opt in item.options || []" :key="opt" :value="opt">{{ optionLabel(opt) }}</option>
        </select>
        <textarea
          v-else-if="item.type === 'string' && item.multiline"
          v-model="item.value"
          rows="8"
          :maxlength="item.maxLength > 0 ? item.maxLength : undefined"
          :placeholder="item.placeholder || undefined"
        ></textarea>
        <input
          v-else-if="item.type === 'string'"
          v-model="item.value"
          :type="item.secret ? 'password' : 'text'"
          :maxlength="item.maxLength > 0 ? item.maxLength : undefined"
          :autocomplete="item.secret ? 'new-password' : 'off'"
          :placeholder="item.placeholder || undefined"
        />
        <textarea
          v-else-if="item.type === 'list'"
          v-model="item.text"
          rows="4"
          :placeholder="item.placeholder || '一行一项'"
        ></textarea>
        <div v-else-if="item.type === 'kv'" class="kv">
          <div v-for="(row, index) in item.rows" :key="index" class="kv-row">
            <input v-model="row.k" placeholder="键" />
            <input v-model="row.v" placeholder="值" />
            <button class="btn ghost sm" :disabled="busy" @click="removeRow(item, index)">删除</button>
          </div>
          <button class="btn sm" :disabled="busy" @click="addRow(item)">添加一行</button>
        </div>

        <p class="cfg-hint">{{ hintOf(item) }}</p>
      </div>
    </div>

    <p v-if="error && items.length > 0" class="error" style="margin-top: 12px">{{ error }}</p>

    <footer v-if="items.length > 0" class="config-actions">
      <button class="btn" :disabled="busy" @click="back">返回</button>
      <button class="btn primary" :disabled="busy || loading" @click="save">
        {{ busy ? '保存中…' : '保存配置' }}
      </button>
    </footer>
    </template>

    <PanelHost
      v-if="activePanelIndex >= 0"
      :view="panelViews[activePanelIndex]"
      :path="panelPath()"
    />
  </section>
</template>
