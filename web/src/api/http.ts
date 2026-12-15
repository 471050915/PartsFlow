import axios from 'axios'
import { ElMessage } from 'element-plus'

const http = axios.create({ baseURL: '/api', timeout: 20000 })

http.interceptors.request.use((cfg) => {
  const uid = localStorage.getItem('pf-uid') ?? '1'
  cfg.headers['X-Operator-Id'] = uid
  cfg.headers['X-Store-Id'] = localStorage.getItem('pf-store') ?? '1'
  return cfg
})

http.interceptors.response.use(
  (resp) => resp.data,
  (err) => {
    const msg =
      err.response?.data?.error ||
      (err.response?.status === 401 ? '缺少身份（请选择用户）' : err.message) ||
      '请求失败'
    ElMessage.error(String(msg))
    return Promise.reject(err)
  },
)

export default http
