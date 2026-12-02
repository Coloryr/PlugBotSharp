<script setup>
import { onMounted, ref } from 'vue'
import { api } from '../../api'
import { notify } from '../../toast'

const props = defineProps({
  // 实例面板接口前缀：admin/instances/{uuid}
  path: { type: String, required: true },
  // 固定范围，填了就不显示内部的范围切换
  fixedScope: { type: String, default: '' }
})

const scopes = [
  { value: 'c2c', label: '单聊' },
  { value: 'group', label: '群聊' },
  { value: 'channel', label: '频道' },
  { value: 'dm', label: '群私信' }
]

const scope = ref(props.fixedScope || 'group')
const records = ref([])
const draft = ref(null)
const loading = ref(false)
const busy = ref('')
const error = ref('')

const NAME_MAX = 14
const DESC_MAX = 30

function emptyItem() {
  return { name: '', desc: '', type: 'command', link: '', only_admin: false }
}

function newPanel() {
  return { items: [emptyItem()], remark: '', version: 0 }
}

/**
 * 调实例面板操作，返回结果里的 data
 */
async function call(key, argument) {
  const res = await api.post(props.path + '/panel/' + encodeURIComponent(key), argument ?? {})

  return res.data
}

async function load() {
  loading.value = true
  error.value = ''

  try {
    const data = await call('panels.list', { scope: scope.value })
    records.value = data?.records || []
  } catch (e) {
    error.value = e.message
    records.value = []
  } finally {
    loading.value = false
  }
}

function switchScope(value) {
  if (scope.value === value) {
    return
  }

  scope.value = value
  records.value = []
  draft.value = null
  load()
}

/**
 * 按 QQ 接口口径算长度：全角字符算 2，ASCII 算 1
 */
function charLen(value) {
  let length = 0

  for (const ch of value || '') {
    length += ch.charCodeAt(0) > 255 ? 2 : 1
  }

  return length
}

function validate(panel) {
  if (!panel.items.length) {
    return '面板至少需要一个条目'
  }

  const names = new Set()

  for (let i = 0; i < panel.items.length; i++) {
    const item = panel.items[i]
    const name = item.name.trim()

    if (!name) {
      return `第 ${i + 1} 个条目缺少元素名称`
    }

    if (charLen(name) > NAME_MAX) {
      return `条目「${name}」名称最多 ${NAME_MAX} 个字符`
    }

    if (names.has(name)) {
      return `条目名称「${name}」重复`
    }

    names.add(name)

    if (!item.desc.trim()) {
      return `条目「${name}」缺少元素描述`
    }

    if (charLen(item.desc.trim()) > DESC_MAX) {
      return `条目「${name}」描述最多 ${DESC_MAX} 个字符`
    }

    if (item.type === 'link' && !item.link.trim()) {
      return `条目「${name}」缺少跳转链接`
    }
  }

  return ''
}

function clean(panel) {
  return {
    items: panel.items.map(item => ({
      ...item,
      name: item.name.trim(),
      desc: item.desc.trim(),
      link: item.link.trim()
    })),
    remark: (panel.remark || '').trim(),
    version: panel.version || 0
  }
}

async function saveDraft() {
  if (!draft.value) {
    return
  }

  const invalid = validate(draft.value)

  if (invalid) {
    error.value = invalid

    return
  }

  busy.value = 'draft'

  try {
    await call('panels.create', {
      panel: clean(draft.value),
      scope: scope.value,
      target_type: null,
      user_openids: null,
      group_openids: null
    })

    draft.value = null
    notify('面板已创建', 'ok')
    await load()
  } catch (e) {
    error.value = e.message
  } finally {
    busy.value = ''
  }
}

async function saveRecord(record) {
  const invalid = validate(record.panel)

  if (invalid) {
    error.value = invalid

    return
  }

  busy.value = record.panel_id

  try {
    await call('panels.update', { panel_id: record.panel_id, panel: clean(record.panel) })
    notify('面板已保存', 'ok')
    await load()
  } catch (e) {
    error.value = e.message
  } finally {
    busy.value = ''
  }
}

async function removeRecord(record) {
  const label = record.panel.remark || record.panel_id

  if (!confirm(`确定删除面板「${label}」吗？此操作不可恢复。`)) {
    return
  }

  busy.value = record.panel_id

  try {
    await call('panels.delete', { panel_id: record.panel_id })
    notify('面板已删除', 'ok')
    await load()
  } catch (e) {
    error.value = e.message
  } finally {
    busy.value = ''
  }
}

function addItem(panel) {
  panel.items.push(emptyItem())
}

function removeItem(panel, index) {
  panel.items.splice(index, 1)
}

function moveItem(panel, index, dir) {
  const target = index + dir

  if (target < 0 || target >= panel.items.length) {
    return
  }

  const items = panel.items
  const current = items[index]

  items[index] = items[target]
  items[target] = current
}

onMounted(() => {
  load()
})
</script>

<template>
  <div class="qqp">
    <div class="qqp-top">
      <div v-if="!fixedScope" class="qqp-scopes">
        <button
          v-for="item in scopes"
          :key="item.value"
          class="btn sm"
          :class="{ primary: scope === item.value }"
          :disabled="loading"
          @click="switchScope(item.value)"
        >
          {{ item.label }}
        </button>
      </div>

      <span class="spacer" />

      <button class="btn sm" :disabled="loading" @click="load">刷新</button>
      <button v-if="!records.length && !draft" class="btn sm primary" :disabled="loading" @click="draft = newPanel()">
        新建面板
      </button>
    </div>

    <p v-if="error" class="error">{{ error }}</p>
    <p v-else-if="!loading && !records.length && !draft" class="empty">
      当前范围下还没有面板。
    </p>

    <div class="qqp-grid">
      <article v-if="draft" class="qqp-card qqp-draft">
        <header class="qqp-head">
          <input v-model="draft.remark" class="qqp-remark" placeholder="面板备注（可选）" />
          <span class="tag">新</span>
        </header>

        <div v-for="(item, index) in draft.items" :key="index" class="qqp-item">
          <div class="qqp-item-row">
            <span class="qqp-index">{{ index + 1 }}</span>
            <input v-model="item.name" class="qqp-name" :maxlength="NAME_MAX" placeholder="名称（必填）" />
            <span class="meta">{{ charLen(item.name) }}/{{ NAME_MAX }}</span>
            <button class="btn ghost sm" :disabled="busy !== ''" @click="moveItem(draft, index, -1)">↑</button>
            <button class="btn ghost sm" :disabled="busy !== ''" @click="moveItem(draft, index, 1)">↓</button>
            <button class="btn danger sm" :disabled="busy !== ''" @click="removeItem(draft, index)">✕</button>
          </div>
          <div class="qqp-item-row">
            <input v-model="item.desc" class="qqp-desc" :maxlength="DESC_MAX" placeholder="描述（必填）" />
            <span class="meta">{{ charLen(item.desc) }}/{{ DESC_MAX }}</span>
            <select v-model="item.type" class="qqp-type">
              <option value="command">命令</option>
              <option value="link">跳转链接</option>
            </select>
            <input v-if="item.type === 'link'" v-model="item.link" class="qqp-link" placeholder="https:// 跳转链接" />
            <label class="qqp-admin"><input v-model="item.only_admin" type="checkbox" />仅管理员</label>
          </div>
        </div>

        <button class="btn ghost sm" :disabled="busy !== ''" @click="addItem(draft)">＋ 添加条目</button>

        <div class="qqp-actions">
          <button class="btn sm" :disabled="busy !== ''" @click="draft = null">取消</button>
          <button class="btn sm primary" :disabled="busy !== ''" @click="saveDraft">创建</button>
        </div>
      </article>

      <article v-for="record in records" :key="record.panel_id" class="qqp-card">
        <header class="qqp-head">
          <input v-model="record.panel.remark" class="qqp-remark" placeholder="面板备注（可选）" />
          <span class="tag">v{{ record.version }}</span>
        </header>

        <div v-for="(item, index) in record.panel.items" :key="index" class="qqp-item">
          <div class="qqp-item-row">
            <span class="qqp-index">{{ index + 1 }}</span>
            <input v-model="item.name" class="qqp-name" :maxlength="NAME_MAX" placeholder="名称（必填）" />
            <span class="meta">{{ charLen(item.name) }}/{{ NAME_MAX }}</span>
            <button class="btn ghost sm" :disabled="busy !== ''" @click="moveItem(record.panel, index, -1)">↑</button>
            <button class="btn ghost sm" :disabled="busy !== ''" @click="moveItem(record.panel, index, 1)">↓</button>
            <button class="btn danger sm" :disabled="busy !== ''" @click="removeItem(record.panel, index)">✕</button>
          </div>
          <div class="qqp-item-row">
            <input v-model="item.desc" class="qqp-desc" :maxlength="DESC_MAX" placeholder="描述（必填）" />
            <span class="meta">{{ charLen(item.desc) }}/{{ DESC_MAX }}</span>
            <select v-model="item.type" class="qqp-type">
              <option value="command">命令</option>
              <option value="link">跳转链接</option>
            </select>
            <input v-if="item.type === 'link'" v-model="item.link" class="qqp-link" placeholder="https:// 跳转链接" />
            <label class="qqp-admin"><input v-model="item.only_admin" type="checkbox" />仅管理员</label>
          </div>
        </div>

        <button class="btn ghost sm" :disabled="busy !== ''" @click="addItem(record.panel)">＋ 添加条目</button>

        <p class="meta qqp-id" :title="record.panel_id">{{ record.updated_at || '无更新时间' }} · {{ record.panel_id }}</p>

        <div class="qqp-actions">
          <button class="btn danger sm" :disabled="busy !== ''" @click="removeRecord(record)">删除</button>
          <button class="btn sm primary" :disabled="busy !== ''" @click="saveRecord(record)">保存</button>
        </div>
      </article>
    </div>
  </div>
</template>
