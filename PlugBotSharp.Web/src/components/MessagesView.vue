<script setup>
import { computed, onBeforeUnmount, onMounted, reactive, ref } from 'vue'
import { api } from '../api'

const components = ref([])
const items = ref([])
const total = ref(0)
const loading = ref(false)
const error = ref('')
const detail = ref(null)
const auto = ref(false)

const filter = reactive({
  direction: '',
  component: '',
  keyword: '',
  from: '',
  to: '',
  page: 1,
  pageSize: 50
})

const pages = computed(() => Math.max(1, Math.ceil(total.value / filter.pageSize)))

const typeName = {
  Text: '文本',
  Image: '图片',
  ImageFile: '图片',
  ImageUrl: '图片',
  List: '组合',
  Mention: 'At',
  Face: '表情',
  Record: '语音',
  Video: '视频',
  Card: '卡片',
  Markdown: 'Markdown',
  Reply: '引用',
  Raw: '直通',
  Event: '事件',
  File: '文件',
  FileUrl: '文件'
}

let timer = null

/**
 * 取组件名，找不到就用 id
 * @param {string} id 组件 id
 */
function componentName(id) {
  const item = components.value.find(x => x.id === id)
  return item ? item.name || item.id : id || '-'
}

/**
 * 组装查询串
 */
function queryString() {
  const params = new URLSearchParams()

  params.set('page', filter.page)
  params.set('pageSize', filter.pageSize)

  for (const key of ['direction', 'component', 'keyword']) {
    if (filter[key]) {
      params.set(key, filter[key])
    }
  }

  if (filter.from) {
    params.set('from', filter.from)
  }

  if (filter.to) {
    params.set('to', filter.to)
  }

  return params.toString()
}

/**
 * 拉一页消息
 */
async function refresh() {
  loading.value = true

  try {
    const res = await api.get('admin/messages?' + queryString())
    items.value = res.data?.items || []
    total.value = res.data?.total || 0
    error.value = ''

    if (detail.value) {
      detail.value = items.value.find(x => x.id === detail.value.id) || detail.value
    }
  } catch (e) {
    error.value = e.message
  } finally {
    loading.value = false
  }
}

/**
 * 条件变了从第一页开始
 */
function search() {
  filter.page = 1
  refresh()
}

function reset() {
  filter.direction = ''
  filter.component = ''
  filter.keyword = ''
  filter.from = ''
  filter.to = ''
  filter.page = 1
  refresh()
}

function goto(page) {
  filter.page = Math.min(Math.max(1, page), pages.value)
  refresh()
}

/**
 * 自动刷新
 */
function toggleAuto() {
  stopTimer()

  if (auto.value) {
    timer = setInterval(refresh, 10000)
  }
}

function stopTimer() {
  if (timer) {
    clearInterval(timer)
    timer = null
  }
}

onMounted(async () => {
  try {
    const res = await api.get('admin/components')
    components.value = (res.data || []).filter(x => x.type !== 'Lib')
  } catch {
    // 组件列表拿不到不影响查消息
  }

  await refresh()
})

onBeforeUnmount(stopTimer)
</script>

<template>
  <section class="section">
    <div class="toolbar align-end">
      <div class="field">
        <label>方向</label>
        <select v-model="filter.direction" @change="search">
          <option value="">全部</option>
          <option value="in">收到</option>
          <option value="out">发出</option>
        </select>
      </div>

      <div class="field">
        <label>组件</label>
        <input
          v-model="filter.component"
          list="message-components"
          placeholder="全部"
          @change="search"
          @keyup.enter="search"
        />
        <datalist id="message-components">
          <option v-for="item in components" :key="item.id" :value="item.id">
            {{ item.name || item.id }}
          </option>
        </datalist>
      </div>

      <div class="field grow">
        <label>关键字</label>
        <input v-model="filter.keyword" placeholder="内容 / 发送者 / 目标" @keyup.enter="search" />
      </div>

      <div class="field">
        <label>开始时间</label>
        <input v-model="filter.from" type="datetime-local" />
      </div>

      <div class="field">
        <label>结束时间</label>
        <input v-model="filter.to" type="datetime-local" />
      </div>

      <button class="btn primary" :disabled="loading" @click="search">查询</button>
      <button class="btn" :disabled="loading" @click="reset">重置</button>
    </div>

    <div class="toolbar">
      <label class="switch">
        <input v-model="auto" type="checkbox" @change="toggleAuto" />
        <span class="track"><span class="thumb" /></span>
        <span class="switch-text">每 10 秒自动刷新</span>
      </label>

      <span class="spacer" />

      <span class="meta">共 {{ total }} 条<template v-if="loading"> · 加载中…</template></span>
      <button class="btn" :disabled="loading" @click="refresh">刷新</button>
    </div>

    <p v-if="error" class="error">{{ error }}</p>

    <div v-if="items.length === 0" class="empty">
      {{ loading ? '加载中…' : '没有符合条件的消息' }}
    </div>

    <table v-else class="table">
      <thead>
        <tr>
          <th style="width: 158px">时间</th>
          <th style="width: 76px">方向</th>
          <th style="width: 150px">组件</th>
          <th style="width: 120px">来源实例</th>
          <th style="width: 210px">会话</th>
          <th style="width: 80px">类型</th>
          <th>内容</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="item in items" :key="item.id" class="clickable" @click="detail = item">
          <td class="mono">{{ item.time }}</td>
          <td>
            <span class="tag" :class="item.direction === 'in' ? 'dir-in' : 'dir-out'">
              {{ item.direction === 'in' ? '收到' : '发出' }}
            </span>
          </td>
          <td>{{ componentName(item.component) }}</td>
          <td
            class="mono msg-instance"
            :title="'来源 ' + (item.sourceInstance || '-') + '，目标 ' + (item.instance || '-')"
          >
            {{ item.sourceInstance || item.instance || '-' }}
          </td>
          <td class="mono">
            <span :title="item.sender">{{ item.sender || '-' }}</span>
            <span class="muted"> → </span>
            <span :title="item.target">{{ item.target || '私聊' }}</span>
          </td>
          <td><span class="tag">{{ typeName[item.type] || item.type }}</span></td>
          <td>
            <span class="msg-preview" :title="item.content">{{ item.content || '（空）' }}</span>
          </td>
        </tr>
      </tbody>
    </table>

    <div v-if="total > 0" class="pager">
      <span class="meta">第 {{ filter.page }} / {{ pages }} 页</span>
      <button class="btn sm" :disabled="filter.page <= 1 || loading" @click="goto(filter.page - 1)">上一页</button>
      <button class="btn sm" :disabled="filter.page >= pages || loading" @click="goto(filter.page + 1)">下一页</button>
    </div>
  </section>

  <div v-if="detail" class="overlay" @click.self="detail = null">
    <div class="dialog wide">
      <header class="dialog-header">
        <h3>消息详情</h3>
        <button class="btn ghost" @click="detail = null">关闭</button>
      </header>

      <dl class="detail-list">
        <dt>时间</dt>
        <dd class="mono">{{ detail.time }}</dd>
        <dt>方向</dt>
        <dd>{{ detail.direction === 'in' ? '收到' : '发出' }}</dd>
        <dt>组件</dt>
        <dd>{{ componentName(detail.component) }} <span class="mono muted">{{ detail.component }}</span></dd>
        <dt>来源实例</dt>
        <dd class="mono">{{ detail.sourceInstance || '-' }}</dd>
        <dt>目标实例</dt>
        <dd class="mono">{{ detail.instance || '-' }}</dd>
        <dt>会话</dt>
        <dd class="mono">{{ detail.senderType }} · {{ detail.sender }} → {{ detail.target || '私聊' }}</dd>
        <dt>引用</dt>
        <dd class="mono">{{ detail.replyId || '-' }}</dd>
        <dt>类型</dt>
        <dd>{{ typeName[detail.type] || detail.type }}</dd>
      </dl>

      <pre class="detail-content">{{ detail.content || '（空）' }}</pre>
    </div>
  </div>
</template>
