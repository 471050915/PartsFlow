<template>
  <div class="not-found">
    <div class="code">404</div>
    <p class="desc">页面不存在或已被移除</p>
    <el-button type="primary" @click="$router.push('/')">返回工作台</el-button>
  </div>
</template>

<script setup lang="ts"></script>

<style scoped>
.not-found {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  min-height: 60vh;
  gap: 12px;
}

.code {
  font-size: 88px;
  font-weight: 800;
  color: #2f6fed;
  line-height: 1;
  letter-spacing: 6px;
}

.desc {
  color: #909399;
  font-size: 14px;
  margin: 0 0 6px;
}
</style>
