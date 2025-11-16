using System;
using System.Data;
using System.Data.SqlClient;
using System.Windows;
using System.Windows.Controls;

namespace WPFLab1_BD
{
    public partial class MainWindow : Window
    {
        private string connectionString = "Data Source=DESKTOP-GMU9MSV;Initial Catalog=udb_skaredinAV_Lab1_6-8;Integrated Security=True;TrustServerCertificate=True";

        public MainWindow()
        {
            InitializeComponent();
        }

        // 1. Исправление даты публикации
        private void BtnFixDate_Click(object sender, RoutedEventArgs e)
        {
            string titleId = tbTitleId.Text.Trim();
            string sql = "UPDATE titles SET pubdate = DATEADD(YEAR, -1, pubdate) WHERE title_id = @TitleId";

            using (SqlConnection conn = new SqlConnection(connectionString))
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@TitleId", titleId);
                conn.Open();
                int rows = cmd.ExecuteNonQuery();
                MessageBox.Show($"Обновлено {rows} записей.");
            }
        }

        // 2. Замена цены книги
        private void BtnChangePrice_Click(object sender, RoutedEventArgs e)
        {
            string bookName = tbBookName.Text.Trim();
            if (!decimal.TryParse(tbNewPrice.Text, out decimal newPrice))
            {
                MessageBox.Show("Введите корректную цену.");
                return;
            }

            string sql = "UPDATE titles SET price = @Price WHERE title = @BookName";

            using (SqlConnection conn = new SqlConnection(connectionString))
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@Price", newPrice);
                cmd.Parameters.AddWithValue("@BookName", bookName);
                conn.Open();
                int rows = cmd.ExecuteNonQuery();
                MessageBox.Show($"Обновлено {rows} записей.");
            }
        }

        // 3. Удаление строк из Sales
        private void BtnDeleteSales_Click(object sender, RoutedEventArgs e)
        {
            string sql = @"
                DELETE FROM Sales
                OUTPUT DELETED.*
                WHERE qty = (SELECT MIN(qty) FROM Sales 
                WHERE title_id = (SELECT title_id FROM titles WHERE title='The Busy Executive''s Database Guide'))";

            using (SqlConnection conn = new SqlConnection(connectionString))
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            using (SqlDataAdapter adapter = new SqlDataAdapter(cmd))
            {
                DataTable dt = new DataTable();
                adapter.Fill(dt);
                dgDeletedSales.ItemsSource = dt.DefaultView;
                MessageBox.Show($"Удалено {dt.Rows.Count} записей.");
            }
        }

        // 4. Среднее число авторов
        private void BtnAverageAuthors_Click(object sender, RoutedEventArgs e)
        {
            string sql = @"
                    SELECT AVG(AuthorCount) 
                    FROM (
                        SELECT COUNT(*) AS AuthorCount
                        FROM titleauthor
                        GROUP BY title_id
                    ) AS t";

            using (SqlConnection conn = new SqlConnection(connectionString))
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            {
                conn.Open();
                object result = cmd.ExecuteScalar();
                tbAverageAuthors.Text = $"Среднее число авторов на издание: {Convert.ToDouble(result):0.00}";
            }
        }
        // 5. Перенос с таблицы на таблицу old, с прошедшей датой.
        private void BtnMoveOldSales_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    // Вставляем записи в Sales_OLD и получаем количество
                    string sqlInsert = @"
                INSERT INTO Sales_OLD (stor_id, title_id, ord_date, qty, payterms)
                SELECT stor_id, title_id, CAST(ord_date AS DATE), qty, payterms
                FROM Sales
                WHERE TRY_CAST(ord_date AS DATE) < CAST(GETDATE() AS DATE);";

                    int rowsInserted;
                    using (SqlCommand cmdInsert = new SqlCommand(sqlInsert, conn))
                    {
                        rowsInserted = cmdInsert.ExecuteNonQuery();
                    }

                    tbResult.Text = $"Перенесено {rowsInserted} записей в Sales_OLD.";

                    if (rowsInserted > 0)
                    {
                        // Удаляем только те строки, которые были перенесены
                        string sqlDelete = @"
                        DELETE S
                        FROM Sales S
                        INNER JOIN Sales_OLD SO
                        ON S.stor_id = SO.stor_id 
                        AND S.title_id = SO.title_id
                        AND CAST(S.ord_date AS DATE) = CAST(SO.ord_date AS DATE)
                        AND S.qty = SO.qty
                        AND S.payterms = SO.payterms
                        WHERE CAST(S.ord_date AS DATE) < CAST(GETDATE() AS DATE);";

                        using (SqlCommand cmdDelete = new SqlCommand(sqlDelete, conn))
                        {
                            int rowsDeleted = cmdDelete.ExecuteNonQuery();
                            tbResult.Text += $"\nУдалено {rowsDeleted} записей из Sales.";
                        }
                    }

                    // Обновляем DataGrid, чтобы показать содержимое Sales_OLD
                    string sqlSelectOld = "SELECT * FROM Sales_OLD";
                    using (SqlDataAdapter adapter = new SqlDataAdapter(sqlSelectOld, conn))
                    {
                        DataTable dtOld = new DataTable();
                        adapter.Fill(dtOld);
                        dgOldSales.ItemsSource = dtOld.DefaultView;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка: " + ex.Message);
            }
        }

        // 6. titles заменяет значение поля ytd_sale.
        private void BtnUpdateYtdSales_Click(object sender, RoutedEventArgs e)
        {
            string sql = @"
                UPDATE titles
                SET ytd_sales = ISNULL(s.TotalQty, 0)
                FROM titles t
                LEFT JOIN (
                    SELECT title_id, SUM(qty) AS TotalQty
                    FROM sales
                    GROUP BY title_id
                ) s ON t.title_id = s.title_id;";

            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();
                    SqlCommand cmd = new SqlCommand(sql, conn);
                    int rowsAffected = cmd.ExecuteNonQuery();
                    MessageBox.Show($"Обновлено строк: {rowsAffected}");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка: " + ex.Message);
            }
        }

        private void BtnLoadBefore_Click(object sender, RoutedEventArgs e)
        {
            LoadTitlesIntoGrid(dgBefore);
        }

        private void BtnLoadAfter_Click(object sender, RoutedEventArgs e)
        {
            LoadTitlesIntoGrid(dgAfter);
        }

        private void LoadTitlesIntoGrid(DataGrid grid)
        {
            string sql = "SELECT title_id, title, ytd_sales FROM titles";

            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                using (SqlDataAdapter adapter = new SqlDataAdapter(sql, conn))
                {
                    DataTable dt = new DataTable();
                    adapter.Fill(dt);
                    grid.ItemsSource = dt.DefaultView;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка: " + ex.Message);
            }
        }
        


        // Показать таблицу titles
        private void BtnShowTitles_Click(object sender, RoutedEventArgs e)
        {
            ShowData("SELECT * FROM titles", dgTitles);
            ShowData("SELECT * FROM titles", dgTitlesPrice);
        }

        // Показать таблицу Sales
        private void BtnShowSales_Click(object sender, RoutedEventArgs e)
        {
            ShowData("SELECT * FROM Sales", dgSales);
        }

        // Показать таблицу titleauthor
        private void BtnShowTitleAuthor_Click(object sender, RoutedEventArgs e)
        {
            ShowData("SELECT * FROM titleauthor", dgTitleAuthor);
        }

        // Универсальный метод для показа таблицы в DataGrid
        private void ShowData(string sql, System.Windows.Controls.DataGrid grid)
        {
            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                using (SqlDataAdapter adapter = new SqlDataAdapter(sql, conn))
                {
                    DataTable dt = new DataTable();
                    adapter.Fill(dt);
                    grid.ItemsSource = dt.DefaultView;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка: " + ex.Message);
            }
        }
    }
}
