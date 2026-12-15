import pandas as pd

def count_jobs(csv_file):
    # Read the CSV file
    df = pd.read_csv(csv_file)

    # Count the number of times each unique job appears
    job_counts = df['Job'].value_counts()

    # Convert the Series to a DataFrame and reset the index
    job_counts_df = job_counts.reset_index()

    # Rename the columns
    job_counts_df.columns = ['Job', 'Count']

    return job_counts_df


# Usage
csv_file = 'output.csv'  # replace with your csv file path
print(count_jobs(csv_file))

