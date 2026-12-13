export async function saveAdminData(values, dependencies) {
  await dependencies.saveAdmin(values, {
    ctx: dependencies.ctx,
    reload: dependencies.reload,
  });
}
