<script setup>
import { onMounted, ref } from 'vue'
import { api } from '../../api'

const props = defineProps({
  // 实例面板接口前缀：admin/instances/{uuid}
  path: { type: String, required: true }
})

const info = ref(null)
const loading = ref(false)
const error = ref('')

async function load() {
  loading.value = true
  error.value = ''

  try {
    const res = await api.post(props.path + '/panel/bot.info', {})
    info.value = res.data
  } catch (e) {
    error.value = e.message
  } finally {
    loading.value = false
  }
}

onMounted(load)
</script>

<template>
  <div class="qqb">
    <div class="qqb-bar">
      <button class="btn sm" :disabled="loading" @click="load">
        {{ loading ? '读取中…' : '刷新' }}
      </button>
    </div>

    <p v-if="error" class="error">{{ error }}</p>
    <p v-else-if="loading" class="empty">读取机器人信息…</p>
    <p v-else-if="!info" class="empty">还没有读取到机器人信息。</p>

    <div v-else class="qqb-card">
      <div class="qqb-head">
        <img v-if="info.avatar" :src="info.avatar" alt="" referrerpolicy="no-referrer" />
        <div v-else class="qqb-avatar">{{ (info.username || '?').slice(0, 1) }}</div>

        <div class="qqb-titles">
          <div class="qqb-name">
            {{ info.username || '-' }}
            <span v-if="info.bot" class="tag">机器人</span>
          </div>
          <div class="qqb-id mono">{{ info.id || '-' }}</div>
        </div>
      </div>

      <dl class="detail-list">
        <dt>机器人 ID</dt>
        <dd class="mono">{{ info.id || '-' }}</dd>
        <dt>名称</dt>
        <dd>{{ info.username || '-' }}</dd>
        <dt>union_openid</dt>
        <dd class="mono">{{ info.union_openid || '-' }}</dd>
        <dt>union_user_account</dt>
        <dd class="mono">{{ info.union_user_account || '-' }}</dd>
        <dt>分享链接</dt>
        <dd class="mono">{{ info.share_url || '-' }}</dd>
        <dt>欢迎语</dt>
        <dd>{{ info.welcome_msg || '-' }}</dd>
      </dl>
    </div>
  </div>
</template>
